using BookStore.IntegrationTests.Infrastructure;
using BookStore.Application.Orders;
using BookStore.Domain.Orders;
using BookStore.IntegrationTests.Payments;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace BookStore.IntegrationTests.Orders;

/// <summary>Một đơn lỗi (trả kho ném exception) không được chặn các đơn khác, và không để lại thay đổi dở dang.</summary>
[Collection(PostgresCollection.Name)]
public class OrderExpirationFaultTests(PostgresFixture postgres) : OrderExpirationTestBase(postgres)
{
    private Guid? _poisonedOrderId;

    private sealed class PoisonedCompensation(IOrderCompensation inner, Func<Guid?> poisoned) : IOrderCompensation
    {
        public Task RestoreStockAsync(IEnumerable<OrderItem> items, DateTime now, CancellationToken cancellationToken) =>
            inner.RestoreStockAsync(items, now, cancellationToken);

        public Task ReleaseCouponAsync(Order order, DateTime now, CancellationToken cancellationToken) =>
            order.Id == poisoned() ? throw new InvalidOperationException("lỗi giả lập") : inner.ReleaseCouponAsync(order, now, cancellationToken);
    }

    protected override void ConfigureExtraServices(IServiceCollection services)
    {
        base.ConfigureExtraServices(services);
        foreach (var d in services.Where(d => d.ServiceType == typeof(IOrderCompensation)).ToList())
            services.Remove(d);
        services.AddScoped<IOrderCompensation>(sp => new PoisonedCompensation(
            new OrderCompensationService(sp.GetRequiredService<Application.Common.Interfaces.IAppDbContext>(), NullLogger<OrderCompensationService>.Instance),
            () => _poisonedOrderId));
    }

    [Fact]
    public async Task Expire_OneOrderFails_OthersStillExpireAndFailedOneRollsBackThenRetries()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var coupon = await CreateCouponAsync(admin, usageLimit: 5);
        var bad = await PlaceVnPayOrderWithCouponAsync(await NewCustomerAsync("a@example.com"), book.Id, 2, "SALE10");
        var good = await PlaceVnPayOrderWithCouponAsync(await NewCustomerAsync("b@example.com"), book.Id, 3, "SALE10");
        _poisonedOrderId = bad.Id;
        Clock.UtcNow += PastDeadline;

        (await RunExpirationAsync()).Should().Be(1);

        (await StatusOfAsync(good.Id)).Should().Be(OrderStatus.Expired);
        (await StatusOfAsync(bad.Id)).Should().Be(OrderStatus.Pending);
        (await StockOfAsync(book.Id)).Should().Be(8); // 10 - 2 - 3 + 3: kho của đơn lỗi chưa trả vì transaction rollback
        (await UsedCountOfAsync(coupon.Id)).Should().Be(1);
        (await CouponUsageCountAsync(bad.Id)).Should().Be(1);
        (await EmailCountAsync("order-expired")).Should().Be(1);

        _poisonedOrderId = null;
        (await RunExpirationAsync()).Should().Be(1);

        (await StatusOfAsync(bad.Id)).Should().Be(OrderStatus.Expired);
        (await StockOfAsync(book.Id)).Should().Be(10);
        (await UsedCountOfAsync(coupon.Id)).Should().Be(0);
    }
}
