using BookStore.IntegrationTests.Infrastructure;
using System.Net;
using BookStore.Domain.Orders;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Orders;

[Collection(PostgresCollection.Name)]
public class OrderExpirationTests(PostgresFixture postgres) : OrderExpirationTestBase(postgres)
{
    protected override IReadOnlyDictionary<string, string> ExtraSettings => new Dictionary<string, string>(base.ExtraSettings)
    {
        ["Order:ExpiryJobBatchSize"] = "2",
    };

    [Fact]
    public async Task Expire_DueVnPayOrder_ExpiresRestoresStockAndCouponAndQueuesEmail()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var coupon = await CreateCouponAsync(admin, usageLimit: 5);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceVnPayOrderWithCouponAsync(customer, book.Id, 3, "SALE10");
        (await StockOfAsync(book.Id)).Should().Be(7);
        (await UsedCountOfAsync(coupon.Id)).Should().Be(1);
        Clock.UtcNow += PastDeadline;

        var expired = await RunExpirationAsync();

        expired.Should().Be(1);
        var stored = await OrderInDbAsync(order.Id);
        (stored.Status, stored.PaymentStatus).Should().Be((OrderStatus.Expired, PaymentStatus.Unpaid));
        stored.UpdatedAt.Should().BeCloseTo(Clock.UtcNow, TimeSpan.FromMilliseconds(1));
        (await StockOfAsync(book.Id)).Should().Be(10);
        (await UsedCountOfAsync(coupon.Id)).Should().Be(0);
        (await CouponUsageCountAsync(order.Id)).Should().Be(0);
        (await EmailCountAsync("order-expired")).Should().Be(1);
        Spy.BooksInvalidations.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Expire_RunTwice_SecondRunChangesNothing()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var coupon = await CreateCouponAsync(admin);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceVnPayOrderWithCouponAsync(customer, book.Id, 3, "SALE10");
        var other = await NewCustomerAsync("b@example.com");
        await PlaceVnPayOrderWithCouponAsync(other, book.Id, 1, "SALE10"); // vẫn Pending trong cả hai lượt chạy
        var third = await NewCustomerAsync("c@example.com"); // đăng nhập trước khi chỉnh đồng hồ: JWT được kiểm tra theo giờ thật
        Clock.UtcNow += TimeSpan.FromMinutes(ExpiryMinutes - 5);
        var later = await PlaceVnPayOrderAsync(third, book.Id, 1);
        Clock.UtcNow += TimeSpan.FromMinutes(6); // hai đơn đầu quá hạn, đơn thứ ba chưa

        (await RunExpirationAsync()).Should().Be(2);
        var stockAfterFirst = await StockOfAsync(book.Id);
        (await RunExpirationAsync()).Should().Be(0);

        (await StockOfAsync(book.Id)).Should().Be(stockAfterFirst).And.Be(9); // 10 - 3 - 1 - 1 + 3 + 1, đơn thứ ba còn giữ 1
        (await UsedCountOfAsync(coupon.Id)).Should().Be(0);
        (await EmailCountAsync("order-expired")).Should().Be(2);
        (await StatusOfAsync(order.Id)).Should().Be(OrderStatus.Expired);
        (await StatusOfAsync(later.Id)).Should().Be(OrderStatus.Pending);
    }

    [Fact]
    public async Task Expire_BeforeDeadline_LeavesOrderPending()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var order = await PlaceVnPayOrderAsync(await NewCustomerAsync("a@example.com"), book.Id, 2);
        Clock.UtcNow += TimeSpan.FromMinutes(ExpiryMinutes - 1);

        (await RunExpirationAsync()).Should().Be(0);

        (await StatusOfAsync(order.Id)).Should().Be(OrderStatus.Pending);
        (await StockOfAsync(book.Id)).Should().Be(3);
    }

    [Theory]
    [InlineData("Pending", "VNPay", "Paid")]
    [InlineData("Processing", "VNPay", "Paid")]
    [InlineData("Cancelled", "VNPay", "Unpaid")]
    [InlineData("Processing", "COD", "Unpaid")]
    public async Task Expire_OrderNotPendingUnpaidVnPay_IsSkipped(string status, string method, string payment)
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var order = await PlaceVnPayOrderAsync(await NewCustomerAsync("a@example.com"), book.Id, 2);
        await ForceOrderStateAsync(order.Id, status, method, payment);
        Clock.UtcNow += PastDeadline;

        (await RunExpirationAsync()).Should().Be(0);

        var stored = await OrderInDbAsync(order.Id);
        stored.Status.ToString().Should().Be(status);
        (await StockOfAsync(book.Id)).Should().Be(3);
        (await EmailCountAsync("order-expired")).Should().Be(0);
    }

    [Fact]
    public async Task Expire_ManyDueOrdersAcrossBatches_ExpiresAllOfThem()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 20);
        var ids = new List<Guid>();
        for (var i = 0; i < 5; i++) // batch size = 2 nên cần 3 lô
            ids.Add((await PlaceVnPayOrderAsync(await NewCustomerAsync($"u{i}@example.com"), book.Id, 1)).Id);
        Clock.UtcNow += PastDeadline;

        (await RunExpirationAsync()).Should().Be(5);

        foreach (var id in ids)
            (await StatusOfAsync(id)).Should().Be(OrderStatus.Expired);
        (await StockOfAsync(book.Id)).Should().Be(20);
    }

    [Fact]
    public async Task Expire_ParallelRuns_RestoreExactlyOnce()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var coupon = await CreateCouponAsync(admin);
        var order = await PlaceVnPayOrderWithCouponAsync(await NewCustomerAsync("a@example.com"), book.Id, 4, "SALE10");
        Clock.UtcNow += PastDeadline;

        var counts = await Task.WhenAll(RunExpirationAsync(), RunExpirationAsync(), RunExpirationAsync());

        counts.Sum().Should().Be(1);
        (await StockOfAsync(book.Id)).Should().Be(10);
        (await UsedCountOfAsync(coupon.Id)).Should().Be(0);
        (await StatusOfAsync(order.Id)).Should().Be(OrderStatus.Expired);
        (await EmailCountAsync("order-expired")).Should().Be(1);
    }

    [Fact]
    public async Task Expire_ParallelWithCustomerCancel_RestoresExactlyOnce()
    {
        // Lặp để cả hai thứ tự thắng đều có cơ hội xảy ra; mỗi vòng dùng một đơn mới.
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 100);
        var coupon = await CreateCouponAsync(admin);
        var customer = await NewCustomerAsync("a@example.com");

        for (var round = 0; round < 6; round++)
        {
            var order = await PlaceVnPayOrderWithCouponAsync(customer, book.Id, 2, "SALE10");
            Clock.UtcNow += PastDeadline;

            var cancel = CancelAsync(customer.Token, order.Id);
            var expire = RunExpirationAsync();
            await Task.WhenAll(cancel, expire);

            var final = await StatusOfAsync(order.Id);
            final.Should().BeOneOf(OrderStatus.Cancelled, OrderStatus.Expired);
            // Đúng một bên thắng: hủy thành công thì job bỏ qua, và ngược lại hủy bị từ chối vì đơn đã Expired.
            (await cancel).StatusCode.Should().Be(final == OrderStatus.Cancelled ? HttpStatusCode.OK : HttpStatusCode.UnprocessableEntity);
            (await expire).Should().Be(final == OrderStatus.Expired ? 1 : 0);
            (await StockOfAsync(book.Id)).Should().Be(100); // trả kho đúng một lần mỗi vòng
            (await UsedCountOfAsync(coupon.Id)).Should().Be(0);
            (await CouponUsageCountAsync(order.Id)).Should().Be(0);
        }
    }
}
