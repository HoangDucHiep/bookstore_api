using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using BookStore.Application.Orders;
using BookStore.Domain.Coupons;
using BookStore.Domain.Orders;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Orders;

[Collection(PostgresCollection.Name)]
public class CheckoutTests(PostgresFixture postgres) : CheckoutTestBase(postgres)
{
    [Fact]
    public async Task Endpoints_WithoutToken_Return401()
    {
        (await SendAsync(HttpMethod.Post, CheckoutUrl, body: new { addressId = Guid.NewGuid(), paymentMethod = "COD" }))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Get, $"{OrdersUrl}/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Checkout_ValidCart_CreatesProcessingUnpaidOrderAndDeductsStock()
    {
        var admin = await LoginAsAdminAsync();
        var plain = await CreateBookAsync(admin, "Sách thường", price: 100_000, stock: 5);
        var discounted = await CreateBookAsync(admin, "Sách giảm giá", price: 120_000, discountPrice: 75_000, stock: 5);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, plain.Id, 2);
        await AddToCartAsync(customer, discounted.Id, 1);

        var response = await CheckoutAsync(customer, note: "Giao giờ hành chính");
        var order = await ReadOrderAsync(response);

        response.Headers.Location!.ToString().Should().EndWith($"{OrdersUrl}/{order.Id}");
        order.Status.Should().Be(OrderStatus.Processing);
        order.PaymentStatus.Should().Be(PaymentStatus.Unpaid);
        order.PaymentMethod.Should().Be(PaymentMethod.COD);
        order.OrderNumber.Should().MatchRegex(@"^BK\d{8}-0001$");
        order.Subtotal.Should().Be(2 * 100_000 + 75_000);
        order.DiscountAmount.Should().Be(0);
        order.ShippingFee.Should().Be(30_000); // 275.000 < 300.000 nên phải trả ship
        order.Items.Should().HaveCount(2);

        (await StockOfAsync(plain.Id)).Should().Be(3);
        (await StockOfAsync(discounted.Id)).Should().Be(4);
        (await CartItemCountAsync(customer)).Should().Be(0);

        // SoldCount chỉ tăng khi đơn Completed (PRD), không phải lúc checkout.
        (await Db.Books.AsNoTracking().SingleAsync(b => b.Id == plain.Id)).SoldCount.Should().Be(0);

        var stored = await Db.Orders.AsNoTracking().Include(o => o.Items).SingleAsync();
        stored.Note.Should().Be("Giao giờ hành chính");
        (stored.ReceiverName, stored.Street).Should().Be(("Nguyễn An", "1 Xuân Thủy"));
        stored.CreatedAt.Should().BeCloseTo(Clock.UtcNow, TimeSpan.FromSeconds(1));
    }

    [Theory]
    // price, qty, couponType, value, max, expectedDiscount, expectedShipping, expectedTotal
    [InlineData(299_999, 1, null, 0, null, 0, 30_000, 329_999)] // ngay dưới ngưỡng miễn phí ship
    [InlineData(300_000, 1, null, 0, null, 0, 0, 300_000)] // đúng ngưỡng: miễn phí
    [InlineData(199_999, 1, "Percent", 10, null, 19_999, 30_000, 210_000)] // 19.999,9 làm tròn xuống
    [InlineData(400_000, 1, "Percent", 50, 100_000, 100_000, 0, 300_000)] // chạm trần, vẫn đạt ngưỡng ship
    [InlineData(320_000, 1, "FixedAmount", 40_000, null, 40_000, 30_000, 310_000)] // giảm xong dưới ngưỡng => tính ship
    [InlineData(100_000, 1, "FixedAmount", 1_000_000, null, 100_000, 30_000, 30_000)] // giảm tối đa bằng subtotal, ship không bị giảm
    public async Task Checkout_Totals_FollowSubtotalDiscountShippingTotal(
        int price, int quantity, string? couponType, int value, int? max, int expDiscount, int expShipping, int expTotal)
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, price: price, stock: 10);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, quantity);
        string? code = null;
        if (couponType is not null)
        {
            code = "SALE";
            await CreateCouponAsync(admin, code, Enum.Parse<CouponType>(couponType), value, max: max);
        }

        var order = await ReadOrderAsync(await CheckoutAsync(customer, couponCode: code));

        order.Subtotal.Should().Be(price * quantity);
        order.DiscountAmount.Should().Be(expDiscount);
        order.ShippingFee.Should().Be(expShipping);
        order.Total.Should().Be(expTotal);
        order.Total.Should().Be(order.Subtotal - order.DiscountAmount + order.ShippingFee);
    }

    [Fact]
    public async Task Checkout_WithCoupon_NormalizesCodeRecordsUsageAndBumpsUsedCount()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, price: 100_000);
        var coupon = await CreateCouponAsync(admin, "SALE10", value: 10);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);

        var order = await ReadOrderAsync(await CheckoutAsync(customer, couponCode: "  sale10 "));

        order.CouponCode.Should().Be("SALE10");
        order.DiscountAmount.Should().Be(10_000);
        var usage = await Db.CouponUsages.AsNoTracking().SingleAsync();
        (usage.CouponId, usage.OrderId, usage.DiscountAmount).Should().Be((coupon.Id, order.Id, 10_000m));
        (await Db.Coupons.AsNoTracking().SingleAsync(c => c.Id == coupon.Id)).UsedCount.Should().Be(1);
    }

    [Fact]
    public async Task Checkout_UsesCurrentDbPriceNotPriceWhenAddedToCart()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, price: 100_000);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);
        await Db.Books.Where(b => b.Id == book.Id).ExecuteUpdateAsync(s => s.SetProperty(b => b.DiscountPrice, 60_000m));

        var order = await ReadOrderAsync(await CheckoutAsync(customer));

        order.Items.Single().UnitPrice.Should().Be(60_000);
        order.Subtotal.Should().Be(60_000);
    }

    [Fact]
    public async Task Checkout_ClientSentPricesTotalsAndStatus_AreIgnored()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, price: 100_000);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);

        var response = await SendAsync(HttpMethod.Post, CheckoutUrl, customer.Token, new
        {
            addressId = customer.AddressId,
            paymentMethod = "COD",
            subtotal = 1,
            total = 1,
            shippingFee = 0,
            discountAmount = 99_999,
            status = "Completed",
            paymentStatus = "Paid",
            items = new[] { new { bookId = book.Id, quantity = 50, unitPrice = 1 } },
        });
        var order = await ReadOrderAsync(response);

        order.Total.Should().Be(130_000);
        order.Status.Should().Be(OrderStatus.Processing);
        order.PaymentStatus.Should().Be(PaymentStatus.Unpaid);
        order.Items.Single().Quantity.Should().Be(1);
        (await StockOfAsync(book.Id)).Should().Be(9);
    }

    [Theory]
    [InlineData("VNPay", HttpStatusCode.UnprocessableEntity)]
    [InlineData("Bitcoin", HttpStatusCode.BadRequest)]
    public async Task Checkout_UnsupportedPaymentMethod_IsRejectedAndNothingChanges(string method, HttpStatusCode expected)
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);

        var response = await CheckoutAsync(customer, paymentMethod: method);

        response.StatusCode.Should().Be(expected);
        (await StockOfAsync(book.Id)).Should().Be(5);
        (await CartItemCountAsync(customer)).Should().Be(1);
        (await OrderCountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Checkout_MissingPaymentMethod_Returns400()
    {
        var customer = await NewCustomerAsync("a@example.com");

        var response = await SendAsync(HttpMethod.Post, CheckoutUrl, customer.Token, new { addressId = customer.AddressId });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Checkout_EmptyCart_Returns422()
    {
        var customer = await NewCustomerAsync("a@example.com");

        var response = await CheckoutAsync(customer);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await OrderCountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Checkout_AddressOfAnotherUserOrUnknown_Returns404AndKeepsCart()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var alice = await NewCustomerAsync("alice@example.com");
        var bob = await NewCustomerAsync("bob@example.com");
        await AddToCartAsync(alice, book.Id, 1);

        (await CheckoutAsync(alice, addressId: bob.AddressId)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await CheckoutAsync(alice, addressId: Guid.NewGuid())).StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await StockOfAsync(book.Id)).Should().Be(5);
        (await CartItemCountAsync(alice)).Should().Be(1);
    }

    [Fact]
    public async Task Checkout_InvalidItems_Returns409ListingEveryInvalidItemAndLeavesEverythingUntouched()
    {
        var admin = await LoginAsAdminAsync();
        var good = await CreateBookAsync(admin, "Sách tốt", stock: 5);
        var discontinued = await CreateBookAsync(admin, "Sách ngừng bán", stock: 5);
        var deleted = await CreateBookAsync(admin, "Sách đã xóa", stock: 5);
        var overStock = await CreateBookAsync(admin, "Sách hết hàng", stock: 5);
        var customer = await NewCustomerAsync("a@example.com");
        foreach (var book in new[] { good, discontinued, deleted, overStock })
            await AddToCartAsync(customer, book.Id, 3);

        await Db.Books.Where(b => b.Id == discontinued.Id).ExecuteUpdateAsync(s => s.SetProperty(b => b.IsDiscontinued, true));
        (await SendAsync(HttpMethod.Delete, $"/api/v1/admin/books/{deleted.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await Db.Books.Where(b => b.Id == overStock.Id).ExecuteUpdateAsync(s => s.SetProperty(b => b.Stock, 2));

        var response = await CheckoutAsync(customer);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await ReadProblemAsync(response);
        var reasons = problem.GetProperty("invalidItems").EnumerateArray()
            .ToDictionary(i => i.GetProperty("bookId").GetGuid(), i => i.GetProperty("reason").GetString());
        reasons.Should().BeEquivalentTo(new Dictionary<Guid, string?>
        {
            [discontinued.Id] = "Discontinued",
            [deleted.Id] = "Deleted",
            [overStock.Id] = "ExceedsStock",
        });

        (await CartItemCountAsync(customer)).Should().Be(4);
        (await StockOfAsync(good.Id)).Should().Be(5);
        (await StockOfAsync(discontinued.Id)).Should().Be(5);
        (await StockOfAsync(deleted.Id)).Should().Be(5);
        (await StockOfAsync(overStock.Id)).Should().Be(2);
        (await OrderCountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Checkout_OrderKeepsSnapshotAfterBookIsEditedAndDeleted()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, "Tên gốc", price: 100_000, stock: 5);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 2);
        var placed = await ReadOrderAsync(await CheckoutAsync(customer));

        await Db.Books.Where(b => b.Id == book.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.Title, "Tên mới").SetProperty(b => b.Price, 999_000m));
        (await SendAsync(HttpMethod.Delete, $"/api/v1/admin/books/{book.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var response = await SendAsync(HttpMethod.Get, $"{OrdersUrl}/{placed.Id}", customer.Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var order = (await response.Content.ReadFromJsonAsync<OrderResponse>())!;
        var item = order.Items.Single();
        (item.Title, item.UnitPrice, item.LineTotal, item.BookId).Should().Be(("Tên gốc", 100_000m, 200_000m, book.Id));
    }

    [Fact]
    public async Task Checkout_WritesConfirmationEmailToOutboxWithEncodedValues()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, "<i>Book</i> & Co", price: 100_000);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);

        var order = await ReadOrderAsync(await CheckoutAsync(customer));

        var email = await Db.EmailOutbox.AsNoTracking().SingleAsync(e => e.TemplateName == "order-placed");
        email.ToEmail.Should().Be("a@example.com");
        email.Subject.Should().Contain(order.OrderNumber);
        email.Body.Should().Contain(order.OrderNumber);
        email.Body.Should().Contain("&lt;i&gt;Book&lt;/i&gt; &amp; Co");
        email.Body.Should().NotContain("<i>Book</i>");
        email.Body.Should().Contain("130.000đ");
        (await CartItemCountAsync(customer)).Should().Be(0);
    }

    [Fact]
    public async Task GetOrder_OwnerGets200_OtherUserGets404()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var alice = await NewCustomerAsync("alice@example.com");
        var bob = await NewCustomerAsync("bob@example.com");
        await AddToCartAsync(alice, book.Id, 1);
        var order = await ReadOrderAsync(await CheckoutAsync(alice));

        (await SendAsync(HttpMethod.Get, $"{OrdersUrl}/{order.Id}", alice.Token)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await SendAsync(HttpMethod.Get, $"{OrdersUrl}/{order.Id}", bob.Token)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Get, $"{OrdersUrl}/{order.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Get, $"{OrdersUrl}/{Guid.NewGuid()}", alice.Token)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task OrderNumber_FollowsDailySequenceInVietnamTime()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 20);
        var customer = await NewCustomerAsync("a@example.com");

        var numbers = new List<string>();
        foreach (var _ in Enumerable.Range(0, 3))
        {
            await AddToCartAsync(customer, book.Id, 1);
            numbers.Add((await ReadOrderAsync(await CheckoutAsync(customer))).OrderNumber);
        }

        var today = OrderNumberFormat.VietnamDate(Clock.UtcNow);
        numbers.Should().Equal(
            OrderNumberFormat.Format(today, 1), OrderNumberFormat.Format(today, 2), OrderNumberFormat.Format(today, 3));
        Regex.IsMatch(numbers[0], @"^BK\d{8}-\d{4}$").Should().BeTrue();
    }

    [Fact]
    public async Task BookUpdate_WithStaleCopyAfterCheckout_IsRejectedInsteadOfOverwritingStock()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 2);

        // Admin mở bản sách (Stock = 5) trước khi checkout trừ kho; PUT của họ ghi đè đọc-rồi-ghi.
        // Đổi Description để luôn có cột thật sự thay đổi (UpdatedAt một mình có thể bị EF coi là không đổi do lệch độ chính xác tick/micro giây) và UPDATE luôn được gửi.
        var stale = await Db.Books.Include(b => b.BookAuthors).SingleAsync(b => b.Id == book.Id);
        await ReadOrderAsync(await CheckoutAsync(customer));
        stale.Update(stale.Title, stale.Slug, stale.Isbn, "Mô tả đã sửa bởi admin", stale.Price, stale.DiscountPrice, 5,
            stale.PublishedYear, stale.Pages, stale.CategoryId, stale.PublisherId, stale.IsDiscontinued,
            stale.BookAuthors.Select(a => a.AuthorId).ToList(), Clock.UtcNow);

        var act = () => Db.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
        Db.ChangeTracker.Clear();
        (await StockOfAsync(book.Id)).Should().Be(3);
    }
}
