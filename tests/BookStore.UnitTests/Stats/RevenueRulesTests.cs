using BookStore.Application.Stats;
using BookStore.Domain.Orders;
using FluentAssertions;

namespace BookStore.UnitTests.Stats;

public class RevenueRulesTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 3, 0, 0, DateTimeKind.Utc);
    private static readonly ShippingAddressSnapshot Address =
        new("Nguyễn An", "0901234567", "Hà Nội", "Cầu Giấy", "Dịch Vọng", "1 Xuân Thủy");

    private static Order PaidVnPayOrder()
    {
        var order = Order.PlaceVnPay(
            Guid.NewGuid(), [new OrderLine(Guid.NewGuid(), "Dế Mèn", 100_000m, 1)], 0m, 0m, null, null, Address, null, Now, Now.AddMinutes(15));
        order.MarkPaid(Now);
        return order;
    }

    [Fact]
    public void Qualifies_PaidProcessingOrder_IsRevenue() =>
        RevenueRules.Qualifies.Compile()(PaidVnPayOrder()).Should().BeTrue();

    [Fact]
    public void Qualifies_LatePaymentOnCancelledOrder_IsNotRevenue()
    {
        var order = Order.PlaceVnPay(
            Guid.NewGuid(), [new OrderLine(Guid.NewGuid(), "Dế Mèn", 100_000m, 1)], 0m, 0m, null, null, Address, null, Now, Now.AddMinutes(15));
        order.Cancel(CancellationActor.Customer, null, Now);
        order.RecordLatePayment(Now);

        RevenueRules.Qualifies.Compile()(order).Should().BeFalse();
    }
}
