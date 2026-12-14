using BookStore.IntegrationTests.Infrastructure;
using BookStore.Application.Orders;
using BookStore.Domain.Orders;
using BookStore.IntegrationTests.Payments;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStore.IntegrationTests.Orders;

/// <summary>Dựng đơn VNPay Pending và chạy tay job hết hạn (worker bị tắt trong test) với đồng hồ giả.</summary>
public abstract class OrderExpirationTestBase(PostgresFixture postgres) : OrderTransitionTestBase(postgres)
{
    protected const int ExpiryMinutes = 20;
    protected static readonly TimeSpan PastDeadline = TimeSpan.FromMinutes(ExpiryMinutes + 1);

    // Khóa VNPay giả chỉ để bật checkout VNPay; job hết hạn không chạm tới VNPay.
    protected override IReadOnlyDictionary<string, string> ExtraSettings => new Dictionary<string, string>(base.ExtraSettings)
    {
        ["VnPay:TmnCode"] = "TESTTMN1",
        ["VnPay:HashSecret"] = "TEST-ONLY-HASH-SECRET-0123456789",
        ["VnPay:BaseUrl"] = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html",
        ["VnPay:ReturnUrl"] = "https://localhost:5001/api/v1/payments/vnpay/return",
        ["Order:PendingExpiryMinutes"] = ExpiryMinutes.ToString(),
    };

    protected async Task<OrderResponse> PlaceVnPayOrderAsync(Customer customer, Guid bookId, int quantity = 1)
    {
        await AddToCartAsync(customer, bookId, quantity);
        return await ReadOrderAsync(await CheckoutAsync(customer, paymentMethod: "VNPay"));
    }

    protected async Task<OrderResponse> PlaceVnPayOrderWithCouponAsync(Customer customer, Guid bookId, int quantity, string couponCode)
    {
        await AddToCartAsync(customer, bookId, quantity);
        return await ReadOrderAsync(await CheckoutAsync(customer, couponCode, paymentMethod: "VNPay"));
    }

    protected async Task<int> RunExpirationAsync(CancellationToken cancellationToken = default)
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IOrderExpirationService>().ExpireDueOrdersAsync(cancellationToken);
    }

    protected Task<int> EmailCountAsync(string template) =>
        Db.EmailOutbox.AsNoTracking().CountAsync(e => e.TemplateName == template);

    protected async Task<OrderStatus> StatusOfAsync(Guid orderId) => (await OrderInDbAsync(orderId)).Status;
}
