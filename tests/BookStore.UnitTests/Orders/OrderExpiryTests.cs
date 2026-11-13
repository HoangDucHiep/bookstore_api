using BookStore.Domain.Common;
using BookStore.Domain.Orders;
using FluentAssertions;

namespace BookStore.UnitTests.Orders;

public class OrderExpiryTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 3, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ExpiresAt = Now.AddMinutes(15);
    private static readonly ShippingAddressSnapshot Address =
        new("Nguyễn An", "0901234567", "Hà Nội", "Cầu Giấy", "Dịch Vọng", "1 Xuân Thủy");

    private static Order PendingVnPay() =>
        Order.PlaceVnPay(Guid.NewGuid(), [new OrderLine(Guid.NewGuid(), "Dế Mèn", 100_000m, 1)], 0m, 0m, null, null, Address, null, Now, ExpiresAt);

    private static void Set(Order order, string property, object value) =>
        typeof(Order).GetProperty(property)!.SetValue(order, value);

    [Fact]
    public void IsDueForExpiry_PendingVnPayAtDeadline_ReturnsTrue()
    {
        PendingVnPay().IsDueForExpiry(ExpiresAt).Should().BeTrue();
    }

    [Fact]
    public void IsDueForExpiry_BeforeDeadline_ReturnsFalse()
    {
        PendingVnPay().IsDueForExpiry(ExpiresAt.AddTicks(-1)).Should().BeFalse();
    }

    [Theory]
    [InlineData(OrderStatus.Processing)]
    [InlineData(OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Expired)]
    [InlineData(OrderStatus.Shipping)]
    [InlineData(OrderStatus.Completed)]
    public void IsDueForExpiry_StatusNotPending_ReturnsFalse(OrderStatus status)
    {
        var order = PendingVnPay();
        Set(order, nameof(Order.Status), status);

        order.IsDueForExpiry(ExpiresAt.AddHours(1)).Should().BeFalse();
    }

    [Fact]
    public void IsDueForExpiry_AlreadyPaid_ReturnsFalse()
    {
        var order = PendingVnPay();
        Set(order, nameof(Order.PaymentStatus), PaymentStatus.Paid);

        order.IsDueForExpiry(ExpiresAt.AddHours(1)).Should().BeFalse();
    }

    [Fact]
    public void IsDueForExpiry_CodOrder_ReturnsFalse()
    {
        var order = PendingVnPay();
        Set(order, nameof(Order.PaymentMethod), PaymentMethod.COD);

        order.IsDueForExpiry(ExpiresAt.AddHours(1)).Should().BeFalse();
    }

    [Fact]
    public void Expire_DueOrder_SetsExpiredAndKeepsUnpaid()
    {
        var order = PendingVnPay();
        var at = ExpiresAt.AddMinutes(1);

        order.Expire(at);

        order.Status.Should().Be(OrderStatus.Expired);
        order.PaymentStatus.Should().Be(PaymentStatus.Unpaid);
        order.UpdatedAt.Should().Be(at);
        order.CancelledAt.Should().BeNull();
    }

    [Fact]
    public void Expire_BeforeDeadline_Throws()
    {
        var order = PendingVnPay();

        var act = () => order.Expire(ExpiresAt.AddSeconds(-1));

        act.Should().Throw<DomainException>();
        order.Status.Should().Be(OrderStatus.Pending);
    }

    [Fact]
    public void Expire_Twice_ThrowsOnSecondCall()
    {
        var order = PendingVnPay();
        order.Expire(ExpiresAt);

        var act = () => order.Expire(ExpiresAt);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Cancel_ExpiredOrder_Throws()
    {
        var order = PendingVnPay();
        order.Expire(ExpiresAt);

        var act = () => order.Cancel(CancellationActor.Admin, null, ExpiresAt);

        act.Should().Throw<DomainException>();
    }
}
