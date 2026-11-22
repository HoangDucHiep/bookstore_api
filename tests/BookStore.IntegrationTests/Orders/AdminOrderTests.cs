using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BookStore.Application.Common.Models;
using BookStore.Application.Orders;
using BookStore.Domain.Orders;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Orders;

[Collection(PostgresCollection.Name)]
public class AdminOrderTests(PostgresFixture postgres) : CheckoutTestBase(postgres)
{
    private const string AdminOrdersUrl = "/api/v1/admin/orders";

    [Fact]
    public async Task AdminEndpoints_WithoutToken_Return401()
    {
        (await SendAsync(HttpMethod.Get, AdminOrdersUrl)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Get, $"{AdminOrdersUrl}/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoints_AsCustomer_Return403()
    {
        var customer = await NewCustomerAsync("customer@example.com");

        (await SendAsync(HttpMethod.Get, AdminOrdersUrl, customer.Token)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Get, $"{AdminOrdersUrl}/{Guid.NewGuid()}", customer.Token)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task List_ReturnsAllOrdersNewestFirstWithCustomerSummary()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, "Sách A", price: 100_000, stock: 10);
        var customerA = await NewCustomerAsync("alice@example.com");
        var customerB = await NewCustomerAsync("bob@example.com");

        var first = await PlaceCodOrderAsync(customerA, book.Id, 1);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
        var second = await PlaceCodOrderAsync(customerB, book.Id, 2);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
        var third = await PlaceCodOrderAsync(customerA, book.Id, 1);

        var response = await SendAsync(HttpMethod.Get, AdminOrdersUrl, admin);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = (await response.Content.ReadFromJsonAsync<PagedResult<AdminOrderListItemResponse>>())!;
        page.Page.Should().Be(1);
        page.PageSize.Should().Be(20);
        page.TotalCount.Should().Be(3);
        page.TotalPages.Should().Be(1);
        page.Items.Select(o => o.Id).Should().Equal(third.Id, second.Id, first.Id);
        page.Items[0].Should().BeEquivalentTo(
            new AdminOrderListItemResponse(
                third.Id, third.OrderNumber, OrderStatus.Processing, PaymentMethod.COD, PaymentStatus.Unpaid,
                third.Total, "alice@example.com", "Nguyễn An", third.CreatedAt),
            options => options.Excluding(x => x.CreatedAt));
        page.Items[0].CreatedAt.Should().BeCloseTo(third.CreatedAt, TimeSpan.FromMilliseconds(1));
        page.Items[1].CustomerEmail.Should().Be("bob@example.com");
    }

    [Fact]
    public async Task List_PaginationBounds_RespectPageSizeAndRejectInvalidBounds()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var customer = await NewCustomerAsync("buyer@example.com");

        var first = await PlaceCodOrderAsync(customer, book.Id, 1);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
        await PlaceCodOrderAsync(customer, book.Id, 1);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
        await PlaceCodOrderAsync(customer, book.Id, 1);

        var page2Response = await SendAsync(HttpMethod.Get, $"{AdminOrdersUrl}?page=2&pageSize=2", admin);
        page2Response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page2 = (await page2Response.Content.ReadFromJsonAsync<PagedResult<AdminOrderListItemResponse>>())!;
        page2.Page.Should().Be(2);
        page2.PageSize.Should().Be(2);
        page2.TotalCount.Should().Be(3);
        page2.TotalPages.Should().Be(2);
        page2.Items.Should().ContainSingle(i => i.Id == first.Id);

        (await SendAsync(HttpMethod.Get, $"{AdminOrdersUrl}?page=0", admin)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync(HttpMethod.Get, $"{AdminOrdersUrl}?pageSize=0", admin)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync(HttpMethod.Get, $"{AdminOrdersUrl}?pageSize=101", admin)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task List_FilterByStatusAndPaymentStatus_ReturnsMatchingOrders()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var customer = await NewCustomerAsync("filter@example.com");

        var processingOrder = await PlaceCodOrderAsync(customer, book.Id, 1);
        var completedPaidOrder = await PlaceCodOrderAsync(customer, book.Id, 1);
        var cancelledOrder = await PlaceCodOrderAsync(customer, book.Id, 1);

        await Db.Orders.Where(o => o.Id == completedPaidOrder.Id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, OrderStatus.Completed)
                .SetProperty(o => o.PaymentStatus, PaymentStatus.Paid));
        await Db.Orders.Where(o => o.Id == cancelledOrder.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Cancelled));

        var byStatus = await ReadListAsync($"{AdminOrdersUrl}?status=Completed", admin);
        byStatus.Items.Should().ContainSingle().Which.Id.Should().Be(completedPaidOrder.Id);

        var byPaymentStatus = await ReadListAsync($"{AdminOrdersUrl}?paymentStatus=Paid", admin);
        byPaymentStatus.Items.Should().ContainSingle().Which.Id.Should().Be(completedPaidOrder.Id);

        var combined = await ReadListAsync($"{AdminOrdersUrl}?status=Processing&paymentStatus=Unpaid", admin);
        combined.Items.Should().ContainSingle().Which.Id.Should().Be(processingOrder.Id);

        var emptyCombo = await ReadListAsync($"{AdminOrdersUrl}?status=Completed&paymentStatus=Unpaid", admin);
        emptyCombo.Items.Should().BeEmpty();

        (await SendAsync(HttpMethod.Get, $"{AdminOrdersUrl}?status=NotAStatus", admin)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task List_SearchByOrderNumber_MatchesExactCaseInsensitiveTrimmedAndRejectsPartial()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var customer = await NewCustomerAsync("search@example.com");

        var first = await PlaceCodOrderAsync(customer, book.Id, 1);
        await PlaceCodOrderAsync(customer, book.Id, 1);

        var exact = await ReadListAsync($"{AdminOrdersUrl}?orderNumber={Uri.EscapeDataString($"  {first.OrderNumber.ToLowerInvariant()}  ")}", admin);
        exact.TotalCount.Should().Be(1);
        exact.Items.Should().ContainSingle().Which.Id.Should().Be(first.Id);

        var partialPrefix = first.OrderNumber[..first.OrderNumber.IndexOf('-')];
        var partial = await ReadListAsync($"{AdminOrdersUrl}?orderNumber={Uri.EscapeDataString(partialPrefix)}", admin);
        partial.TotalCount.Should().Be(0);
        partial.Items.Should().BeEmpty();

        var blank = await ReadListAsync($"{AdminOrdersUrl}?orderNumber=%20%20", admin);
        blank.TotalCount.Should().Be(2);
    }

    [Fact]
    public async Task Get_UnknownId_Returns404()
    {
        var admin = await LoginAsAdminAsync();

        var response = await SendAsync(HttpMethod.Get, $"{AdminOrdersUrl}/{Guid.NewGuid()}", admin);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Get_ReturnsFullDetailAndPreservesSnapshotsAfterBookCouponAndAddressDeletion()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, "Sách Gốc", price: 120_000, discountPrice: 90_000, stock: 10);
        var coupon = await CreateCouponAsync(admin, "SALE10", value: 10);
        var customer = await NewCustomerAsync("detail@example.com");

        (await SendAsync(HttpMethod.Put, "/api/v1/me", customer.Token, new { fullName = "Trần Minh", phone = "0988777666" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var order = await PlaceCodOrderAsync(customer, book.Id, 2, couponCode: "SALE10", note: "Giao buổi sáng");

        // Xóa mềm sách, xóa mềm coupon và xóa địa chỉ giao hàng sau khi đặt đơn.
        (await SendAsync(HttpMethod.Delete, $"/api/v1/admin/books/{book.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Delete, $"/api/v1/admin/coupons/{coupon.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Delete, $"/api/v1/me/addresses/{customer.AddressId}", customer.Token)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var response = await SendAsync(HttpMethod.Get, $"{AdminOrdersUrl}/{order.Id}", admin);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var rawJson = await response.Content.ReadAsStringAsync();
        var detail = JsonSerializer.Deserialize<AdminOrderDetailResponse>(rawJson, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

        detail.Id.Should().Be(order.Id);
        detail.OrderNumber.Should().Be(order.OrderNumber);
        detail.Status.Should().Be(OrderStatus.Processing);
        detail.PaymentMethod.Should().Be(PaymentMethod.COD);
        detail.PaymentStatus.Should().Be(PaymentStatus.Unpaid);
        detail.Subtotal.Should().Be(180_000);
        detail.DiscountAmount.Should().Be(18_000);
        detail.ShippingFee.Should().Be(30_000);
        detail.Total.Should().Be(192_000);
        detail.CouponCode.Should().Be("SALE10");
        detail.Note.Should().Be("Giao buổi sáng");
        detail.ExpiresAt.Should().BeNull();
        detail.PaidAt.Should().BeNull();
        detail.CancelledAt.Should().BeNull();
        detail.CancelReason.Should().BeNull();
        detail.CreatedAt.Should().BeCloseTo(order.CreatedAt, TimeSpan.FromMilliseconds(1));

        detail.Customer.Email.Should().Be("detail@example.com");
        detail.Customer.FullName.Should().Be("Trần Minh");
        detail.Customer.Phone.Should().Be("0988777666");
        detail.Customer.Id.Should().NotBeEmpty();

        detail.ShippingAddress.Should().Be(new OrderAddressResponse(
            "Nguyễn An", "0901234567", TestLocations.HanoiName, TestLocations.CauGiayWardName, "1 Xuân Thủy"));

        detail.Items.Should().ContainSingle().Which.Should().Be(new OrderItemResponse(
            book.Id, "Sách Gốc", 90_000, 2, 180_000));

        AssertNoSensitiveFields(rawJson);
    }

    private static void AssertNoSensitiveFields(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var propertyNames = CollectPropertyNames(doc.RootElement).Select(n => n.ToLowerInvariant()).ToList();
        propertyNames.Should().NotContain(n =>
            n.Contains("password") || n.Contains("token") || n.Contains("hash") || n.Contains("secret"));
    }

    private static IEnumerable<string> CollectPropertyNames(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var prop in element.EnumerateObject())
                {
                    yield return prop.Name;
                    foreach (var nested in CollectPropertyNames(prop.Value))
                        yield return nested;
                }
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    foreach (var nested in CollectPropertyNames(item))
                        yield return nested;
                }
                break;
        }
    }

    private async Task<PagedResult<AdminOrderListItemResponse>> ReadListAsync(string url, string adminToken)
    {
        var response = await SendAsync(HttpMethod.Get, url, adminToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PagedResult<AdminOrderListItemResponse>>())!;
    }

    private async Task<OrderResponse> PlaceCodOrderAsync(Customer customer, Guid bookId, int quantity, string? couponCode = null, string? note = null)
    {
        await AddToCartAsync(customer, bookId, quantity);
        return await ReadOrderAsync(await CheckoutAsync(customer, couponCode: couponCode, note: note));
    }
}
