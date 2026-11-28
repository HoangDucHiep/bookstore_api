using System.Net;
using BookStore.Application.Orders;
using BookStore.Domain.Orders;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStore.IntegrationTests.Orders;

[Collection(PostgresCollection.Name)]
public class OrderCancellationTests(PostgresFixture postgres) : OrderTransitionTestBase(postgres)
{
    [Fact]
    public async Task Cancel_CodProcessing_RestoresStockCancelsOrderAndKeepsRecord()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 3);
        (await StockOfAsync(book.Id)).Should().Be(7);

        var cancelled = await ReadOkOrderAsync(await CancelAsync(customer.Token, order.Id, "Đổi ý"));

        cancelled.Status.Should().Be(OrderStatus.Cancelled);
        (await StockOfAsync(book.Id)).Should().Be(10);
        var db = await OrderInDbAsync(order.Id);
        (db.Status, db.CancelReason).Should().Be((OrderStatus.Cancelled, "Đổi ý"));
        db.CancelledAt.Should().BeCloseTo(Clock.UtcNow, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task Cancel_WithoutBody_UsesDefaultReason()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 1);

        (await CancelAsync(customer.Token, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await OrderInDbAsync(order.Id)).CancelReason.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Cancel_ReasonTooLong_Returns400AndChangesNothing()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 1);

        var response = await CancelAsync(customer.Token, order.Id, new string('x', 501));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await OrderInDbAsync(order.Id)).Status.Should().Be(OrderStatus.Processing);
        (await StockOfAsync(book.Id)).Should().Be(4);
    }

    [Fact]
    public async Task Cancel_BookSoftDeletedAfterOrder_StillRestoresStock()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 2);
        (await SendAsync(HttpMethod.Delete, $"/api/v1/admin/books/{book.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Db.Books.AsNoTracking().AnyAsync(b => b.Id == book.Id)).Should().BeFalse(); // đã bị ẩn bởi query filter

        (await CancelAsync(customer.Token, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await StockOfAsync(book.Id)).Should().Be(5);
    }

    [Fact]
    public async Task Cancel_OrderWithCoupon_DeletesUsageAndDecrementsUsedCount()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var coupon = await CreateCouponAsync(admin, usageLimit: 1);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 1, "SALE10");
        (await UsedCountOfAsync(coupon.Id)).Should().Be(1);
        (await CouponUsageCountAsync(order.Id)).Should().Be(1);

        (await CancelAsync(customer.Token, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await UsedCountOfAsync(coupon.Id)).Should().Be(0);
        (await CouponUsageCountAsync(order.Id)).Should().Be(0);

        // Lượt đã trả nên người khác dùng lại được coupon giới hạn 1 lượt.
        var other = await NewCustomerAsync("b@example.com");
        await PlaceCodOrderAsync(other, book.Id, 1, "SALE10");
        (await UsedCountOfAsync(coupon.Id)).Should().Be(1);
    }

    [Fact]
    public async Task Cancel_WhenCouponUsedCountAlreadyZero_NeverGoesNegative()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var coupon = await CreateCouponAsync(admin);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 1, "SALE10");
        await Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Coupons" SET "UsedCount" = 0 WHERE "Id" = {coupon.Id}""");

        (await CancelAsync(customer.Token, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await UsedCountOfAsync(coupon.Id)).Should().Be(0);
        (await CouponUsageCountAsync(order.Id)).Should().Be(0);
    }

    [Fact]
    public async Task Cancel_CouponSoftDeletedAfterOrder_StillReleasesUsage()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var coupon = await CreateCouponAsync(admin);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 1, "SALE10");
        (await SendAsync(HttpMethod.Delete, $"/api/v1/admin/coupons/{coupon.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await CancelAsync(customer.Token, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await UsedCountOfAsync(coupon.Id)).Should().Be(0);
    }

    [Fact]
    public async Task Cancel_OtherUsersOrder_Returns404AndChangesNothing()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var alice = await NewCustomerAsync("alice@example.com");
        var bob = await NewCustomerAsync("bob@example.com");
        var order = await PlaceCodOrderAsync(alice, book.Id, 2);

        (await CancelAsync(bob.Token, order.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await CancelAsync(bob.Token, Guid.NewGuid())).StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await OrderInDbAsync(order.Id)).Status.Should().Be(OrderStatus.Processing);
        (await StockOfAsync(book.Id)).Should().Be(3);
    }

    [Fact]
    public async Task Cancel_WithoutToken_Returns401()
    {
        var response = await CancelAsync(null!, Guid.NewGuid());

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("Shipping")]
    [InlineData("Completed")]
    public async Task Cancel_CustomerOnShippingOrCompleted_Returns422AndKeepsStock(string status)
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 2);
        (await ShipAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);
        if (status == "Completed")
            (await CompleteAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await CancelAsync(customer.Token, order.Id)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        (await OrderInDbAsync(order.Id)).Status.ToString().Should().Be(status);
        (await StockOfAsync(book.Id)).Should().Be(3);
    }

    [Fact]
    public async Task Cancel_Twice_RestoresStockAndCouponOnlyOnce()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var coupon = await CreateCouponAsync(admin);
        var first = await NewCustomerAsync("a@example.com");
        var second = await NewCustomerAsync("b@example.com");
        var order = await PlaceCodOrderAsync(first, book.Id, 2, "SALE10");
        await PlaceCodOrderAsync(second, book.Id, 1, "SALE10");

        (await CancelAsync(first.Token, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await CancelAsync(first.Token, order.Id)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await AdminCancelAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        (await StockOfAsync(book.Id)).Should().Be(4); // 5 - 2 - 1 + 2
        (await UsedCountOfAsync(coupon.Id)).Should().Be(1);
        (await Db.EmailOutbox.AsNoTracking().CountAsync(e => e.TemplateName == "order-cancelled")).Should().Be(1);
    }

    [Fact]
    public async Task Cancel_WritesCancellationEmailWithOrderNumberAndEncodedValues()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 1);

        (await CancelAsync(customer.Token, order.Id, "<b>Đổi ý</b> & mua chỗ khác")).StatusCode.Should().Be(HttpStatusCode.OK);

        var email = await Db.EmailOutbox.AsNoTracking().SingleAsync(e => e.TemplateName == "order-cancelled");
        email.ToEmail.Should().Be("a@example.com");
        email.Subject.Should().Contain(order.OrderNumber);
        email.Body.Should().Contain(order.OrderNumber);
        email.Body.Should().Contain("&lt;b&gt;").And.Contain("&lt;/b&gt; &amp; mua");
        email.Body.Should().NotContain("<b>");
    }

    [Fact]
    public async Task Cancel_InvalidatesBookCacheOnSuccessOnly()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 1);
        var before = Spy.BooksInvalidations;

        (await CancelAsync(customer.Token, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);
        Spy.BooksInvalidations.Should().Be(before + 1);

        (await CancelAsync(customer.Token, order.Id)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        Spy.BooksInvalidations.Should().Be(before + 1);
    }

    [Fact]
    public async Task AdminCancel_PaidVnPayProcessing_BecomesRefundedAndRestoresStock()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 2);
        await ForceOrderStateAsync(order.Id, "Processing", "VNPay", "Paid");

        // Customer không hủy được đơn VNPay đã thanh toán.
        (await CancelAsync(customer.Token, order.Id)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await StockOfAsync(book.Id)).Should().Be(3);

        var cancelled = await ReadOkOrderAsync(await AdminCancelAsync(admin, order.Id, "Khách yêu cầu"));

        cancelled.Status.Should().Be(OrderStatus.Cancelled);
        cancelled.PaymentStatus.Should().Be(PaymentStatus.Refunded);
        (await StockOfAsync(book.Id)).Should().Be(5);
    }

    [Fact]
    public async Task Cancel_VnPayPendingByCustomer_IsAllowedAndStaysUnpaid()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 1);
        await ForceOrderStateAsync(order.Id, "Pending", "VNPay", "Unpaid");

        var cancelled = await ReadOkOrderAsync(await CancelAsync(customer.Token, order.Id));

        cancelled.PaymentStatus.Should().Be(PaymentStatus.Unpaid);
        (await StockOfAsync(book.Id)).Should().Be(5);
    }

    [Fact]
    public async Task AdminCancel_ShippingOrder_Returns422()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 1);
        (await ShipAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await AdminCancelAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        (await StockOfAsync(book.Id)).Should().Be(4);
    }

    [Fact]
    public async Task AdminCancel_CustomerToken_Returns403()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 1);

        (await AdminCancelAsync(customer.Token, order.Id)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await OrderInDbAsync(order.Id)).Status.Should().Be(OrderStatus.Processing);
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }

    [Fact]
    public async Task ReleaseCoupon_WhenUsedCountAlreadyZero_LogsDriftWarningWithIdsOnly()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var coupon = await CreateCouponAsync(admin);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 1, "SALE10");
        await Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Coupons" SET "UsedCount" = 0 WHERE "Id" = {coupon.Id}""");
        var logger = new CapturingLogger<OrderCompensationService>();
        var tracked = await Db.Orders.SingleAsync(o => o.Id == order.Id);

        await new OrderCompensationService(Db, logger).ReleaseCouponAsync(tracked, DateTime.UtcNow, CancellationToken.None);

        (await UsedCountOfAsync(coupon.Id)).Should().Be(0);
        (await CouponUsageCountAsync(order.Id)).Should().Be(0);
        var warning = logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Warning).Subject;
        warning.Message.Should().Contain(coupon.Id.ToString()).And.Contain(order.Id.ToString());
        warning.Message.Should().NotContain("a@example.com");
    }
}
