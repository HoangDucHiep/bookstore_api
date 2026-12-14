using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Addresses;
using BookStore.Application.Common.Models;
using BookStore.Application.Orders;
using BookStore.Domain.Coupons;
using BookStore.Domain.Orders;
using BookStore.Infrastructure.Email;
using BookStore.Infrastructure.Persistence;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BookStore.IntegrationTests.Orders;

[Collection(PostgresCollection.Name)]
public class OrderHistoryTests(PostgresFixture postgres) : CheckoutTestBase(postgres)
{
    private async Task<OrderResponse> PlaceOrderAsync(Customer customer, params (Guid BookId, int Qty)[] items)
    {
        foreach (var (bookId, qty) in items)
            await AddToCartAsync(customer, bookId, qty);
        return await ReadOrderAsync(await CheckoutAsync(customer));
    }

    private async Task<PagedResult<OrderListItemResponse>> GetOrdersAsync(Customer customer, string queryString = "")
    {
        var url = string.IsNullOrEmpty(queryString) ? OrdersUrl : $"{OrdersUrl}?{queryString}";
        var response = await SendAsync(HttpMethod.Get, url, customer.Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PagedResult<OrderListItemResponse>>())!;
    }

    [Fact]
    public async Task List_WithoutToken_Returns401()
    {
        (await SendAsync(HttpMethod.Get, OrdersUrl)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ListAndDetail_IsolateUsers_ReturnNewestFirstWithCompactDto()
    {
        var admin = await LoginAsAdminAsync();
        var book1 = await CreateBookAsync(admin, "Sách Một", price: 100_000, stock: 10);
        var book2 = await CreateBookAsync(admin, "Sách Hai", price: 50_000, stock: 10);
        var alice = await NewCustomerAsync("alice@example.com");
        var bob = await NewCustomerAsync("bob@example.com");

        var first = await PlaceOrderAsync(alice, (book1.Id, 1));
        Clock.UtcNow = Clock.UtcNow.AddMinutes(5);
        var second = await PlaceOrderAsync(alice, (book1.Id, 1), (book2.Id, 2));
        Clock.UtcNow = Clock.UtcNow.AddMinutes(5);
        var bobOrder = await PlaceOrderAsync(bob, (book1.Id, 1));

        var list = await GetOrdersAsync(alice);

        list.Page.Should().Be(1);
        list.PageSize.Should().Be(20);
        list.TotalCount.Should().Be(2);
        list.Items.Should().HaveCount(2);
        list.Items.Select(i => i.Id).Should().Equal(second.Id, first.Id);
        list.Items.Should().NotContain(i => i.Id == bobOrder.Id);

        var firstItem = list.Items[0];
        firstItem.Id.Should().Be(second.Id);
        firstItem.OrderNumber.Should().Be(second.OrderNumber);
        firstItem.Status.Should().Be(OrderStatus.Processing);
        firstItem.PaymentStatus.Should().Be(PaymentStatus.Unpaid);
        firstItem.Total.Should().Be(second.Total);
        firstItem.ItemCount.Should().Be(2);
        firstItem.CreatedAt.Should().BeCloseTo(second.CreatedAt, TimeSpan.FromMilliseconds(1));
        list.Items[1].ItemCount.Should().Be(1);

        (await SendAsync(HttpMethod.Get, $"{OrdersUrl}/{bobOrder.Id}", alice.Token))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task List_WhenUserHasNoOrders_ReturnsEmptyPage()
    {
        var alice = await NewCustomerAsync("alice@example.com");

        var list = await GetOrdersAsync(alice);

        list.Items.Should().BeEmpty();
        list.TotalCount.Should().Be(0);
        list.TotalPages.Should().Be(0);
        list.Page.Should().Be(1);
        list.PageSize.Should().Be(20);
    }

    [Fact]
    public async Task List_PaginatesNewestFirst()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var alice = await NewCustomerAsync("alice@example.com");

        var created = new List<OrderResponse>();
        for (var i = 0; i < 3; i++)
        {
            Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
            created.Add(await PlaceOrderAsync(alice, (book.Id, 1)));
        }

        var page2 = await GetOrdersAsync(alice, "page=2&pageSize=2");

        page2.Page.Should().Be(2);
        page2.PageSize.Should().Be(2);
        page2.TotalCount.Should().Be(3);
        page2.TotalPages.Should().Be(2);
        page2.Items.Should().ContainSingle().Which.Id.Should().Be(created[0].Id);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("status=InvalidStatus")]
    [InlineData("status=999")]
    public async Task List_InvalidQuery_Returns400(string query)
    {
        var alice = await NewCustomerAsync("alice@example.com");

        var response = await SendAsync(HttpMethod.Get, $"{OrdersUrl}?{query}", alice.Token);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task List_FiltersByStatus()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var alice = await NewCustomerAsync("alice@example.com");

        var processingOrder = await PlaceOrderAsync(alice, (book.Id, 1));
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
        var completedOrder = await PlaceOrderAsync(alice, (book.Id, 1));

        await Db.Orders.Where(o => o.Id == completedOrder.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Completed));

        var completed = await GetOrdersAsync(alice, "status=Completed");
        completed.TotalCount.Should().Be(1);
        completed.Items.Should().ContainSingle().Which.Id.Should().Be(completedOrder.Id);

        var processing = await GetOrdersAsync(alice, "status=processing");
        processing.TotalCount.Should().Be(1);
        processing.Items.Should().ContainSingle().Which.Id.Should().Be(processingOrder.Id);
    }

    [Fact]
    public async Task ListAndDetail_PreserveSnapshotsAfterBookAndAddressAreModifiedOrDeleted()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, "Tên gốc", price: 100_000, discountPrice: 80_000, stock: 5);
        await CreateCouponAsync(admin, "SALE10", CouponType.Percent, 10);
        var customer = await NewCustomerAsync("alice@example.com");
        await AddToCartAsync(customer, book.Id, 2);

        var placed = await ReadOrderAsync(await CheckoutAsync(customer, couponCode: "SALE10", note: "Gọi trước khi giao"));

        await Db.Books.Where(b => b.Id == book.Id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.Title, "Tên mới")
                .SetProperty(b => b.Price, 999_000m)
                .SetProperty(b => b.DiscountPrice, (decimal?)null));
        (await SendAsync(HttpMethod.Delete, $"/api/v1/admin/books/{book.Id}", admin))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await SendAsync(HttpMethod.Put, $"/api/v1/me/addresses/{customer.AddressId}", customer.Token,
            new AddressRequest("Người Khác", "0999999999", TestLocations.HoChiMinhCode, TestLocations.SaiGonWardCode, "99 Lê Lợi", true)))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var list = await GetOrdersAsync(customer);
        list.Items.Should().ContainSingle().Which.Total.Should().Be(174_000m);

        var detailResponse = await SendAsync(HttpMethod.Get, $"{OrdersUrl}/{placed.Id}", customer.Token);
        detailResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var detail = (await detailResponse.Content.ReadFromJsonAsync<OrderResponse>())!;

        detail.Subtotal.Should().Be(160_000m);
        detail.DiscountAmount.Should().Be(16_000m);
        detail.ShippingFee.Should().Be(30_000m);
        detail.Total.Should().Be(174_000m);
        detail.CouponCode.Should().Be("SALE10");
        detail.PaymentMethod.Should().Be(PaymentMethod.COD);
        detail.PaymentStatus.Should().Be(PaymentStatus.Unpaid);
        detail.Note.Should().Be("Gọi trước khi giao");
        detail.ShippingAddress.Should().Be(new OrderAddressResponse(
            "Nguyễn An", "0901234567", TestLocations.HanoiName, TestLocations.CauGiayWardName, "1 Xuân Thủy"));

        var item = detail.Items.Single();
        item.Should().Be(new OrderItemResponse(book.Id, "Tên gốc", 80_000m, 2, 160_000m));
    }

    [Fact]
    public async Task List_ExecutesConstantQueryCountWithoutNPlusOne()
    {
        var admin = await LoginAsAdminAsync();
        var book1 = await CreateBookAsync(admin, "Sách 1", stock: 20);
        var book2 = await CreateBookAsync(admin, "Sách 2", stock: 20);
        var customer = await NewCustomerAsync("alice@example.com");

        var counter = new SqlCommandCounter();
        using var instrumentedFactory = new BookStoreApiFactory(Db.Database.GetConnectionString()!)
            .WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                foreach (var d in services.Where(d => d.ServiceType == typeof(IHostedService)
                                                      && d.ImplementationType == typeof(EmailOutboxWorker)).ToList())
                    services.Remove(d);
                var descriptor = services.Single(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
                services.Remove(descriptor);
                services.AddDbContext<AppDbContext>(options =>
                    options.UseNpgsql(Db.Database.GetConnectionString()!)
                        .AddInterceptors(counter));
            }));
        using var client = instrumentedFactory.CreateClient();

        async Task<(int SqlCount, int Items)> MeasureAsync()
        {
            counter.Reset();
            var request = new HttpRequestMessage(HttpMethod.Get, $"{OrdersUrl}?page=1&pageSize=50");
            request.Headers.Authorization = new("Bearer", customer.Token);
            var response = await client.SendAsync(request);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var result = (await response.Content.ReadFromJsonAsync<PagedResult<OrderListItemResponse>>())!;
            return (counter.Count, result.Items.Count);
        }

        for (var i = 0; i < 2; i++)
            await PlaceOrderAsync(customer, (book1.Id, 1), (book2.Id, 1));
        var small = await MeasureAsync();

        for (var i = 0; i < 3; i++)
            await PlaceOrderAsync(customer, (book1.Id, 1), (book2.Id, 1));
        var large = await MeasureAsync();

        small.Items.Should().Be(2);
        large.Items.Should().Be(5);
        // Đúng 2 câu: một COUNT cho phân trang và một SELECT projection kèm đếm OrderItems.
        small.SqlCount.Should().Be(2);
        large.SqlCount.Should().Be(small.SqlCount);
    }

    private sealed class SqlCommandCounter : DbCommandInterceptor
    {
        public int Count { get; private set; }

        public void Reset() => Count = 0;

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
        {
            Count++;
            return base.ReaderExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Count++;
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
