using BookStore.Domain.Common;
using BookStore.Domain.Orders;
using FluentAssertions;

namespace BookStore.UnitTests.Orders;

/// <summary>Bảng chuyển trạng thái trong PRD mục 5: mọi cặp (trạng thái, người thực hiện) hợp lệ và không hợp lệ.</summary>
public class OrderStateMachineTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 3, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Later = Now.AddHours(2);
    private static readonly ShippingAddressSnapshot Address =
        new("Nguyễn An", "0901234567", "Hà Nội", "Cầu Giấy", "Dịch Vọng", "1 Xuân Thủy");

    // Order chỉ có factory COD Processing; các trạng thái còn lại dựng bằng reflection vì IPN/job hết hạn thuộc ticket khác.
    private static Order OrderIn(OrderStatus status, PaymentMethod method, PaymentStatus payment)
    {
        var order = Order.PlaceCod(Guid.NewGuid(), [new OrderLine(Guid.NewGuid(), "Dế Mèn", 100_000m, 1)], 0m, 0m, null, null, Address, null, Now);
        Set(order, nameof(Order.Status), status);
        Set(order, nameof(Order.PaymentMethod), method);
        Set(order, nameof(Order.PaymentStatus), payment);
        return order;
    }

    private static void Set(Order order, string property, object value) =>
        typeof(Order).GetProperty(property)!.SetValue(order, value);

    private static Order Cod(OrderStatus status, PaymentStatus payment = PaymentStatus.Unpaid) =>
        OrderIn(status, PaymentMethod.COD, payment);

    private static Order VnPay(OrderStatus status, PaymentStatus payment = PaymentStatus.Unpaid) =>
        OrderIn(status, PaymentMethod.VNPay, payment);

    // ---- Customer cancel ----

    [Fact]
    public void Cancel_CustomerOnVnPayPending_Cancels()
    {
        var order = VnPay(OrderStatus.Pending);

        order.Cancel(CancellationActor.Customer, "Đổi ý", Later);

        order.Status.Should().Be(OrderStatus.Cancelled);
        order.PaymentStatus.Should().Be(PaymentStatus.Unpaid);
        order.CancelledAt.Should().Be(Later);
        order.CancelReason.Should().Be("Đổi ý");
        order.UpdatedAt.Should().Be(Later);
    }

    [Fact]
    public void Cancel_CustomerOnCodProcessing_Cancels()
    {
        var order = Cod(OrderStatus.Processing);

        order.Cancel(CancellationActor.Customer, null, Later);

        order.Status.Should().Be(OrderStatus.Cancelled);
        order.CancelReason.Should().BeNull();
    }

    [Fact]
    public void Cancel_CustomerOnPaidVnPayProcessing_Throws()
    {
        var order = VnPay(OrderStatus.Processing, PaymentStatus.Paid);

        var act = () => order.Cancel(CancellationActor.Customer, null, Later);

        act.Should().Throw<DomainException>();
        order.Status.Should().Be(OrderStatus.Processing);
        order.PaymentStatus.Should().Be(PaymentStatus.Paid);
    }

    [Fact]
    public void Cancel_CustomerOnCodPending_Throws() =>
        FluentActions.Invoking(() => Cod(OrderStatus.Pending).Cancel(CancellationActor.Customer, null, Later))
            .Should().Throw<DomainException>();

    [Fact]
    public void Cancel_CustomerOnVnPayPendingWithBlankReason_StoresNull()
    {
        var order = VnPay(OrderStatus.Pending);

        order.Cancel(CancellationActor.Customer, "   ", Later);

        order.CancelReason.Should().BeNull();
    }

    // ---- Admin cancel ----

    [Theory]
    [InlineData(PaymentMethod.VNPay, OrderStatus.Pending, PaymentStatus.Unpaid, PaymentStatus.Unpaid)]
    [InlineData(PaymentMethod.VNPay, OrderStatus.Processing, PaymentStatus.Paid, PaymentStatus.Refunded)]
    [InlineData(PaymentMethod.COD, OrderStatus.Processing, PaymentStatus.Unpaid, PaymentStatus.Unpaid)]
    public void Cancel_AdminOnPendingOrProcessing_CancelsAndRefundsOnlyPaidOrders(
        PaymentMethod method, OrderStatus status, PaymentStatus before, PaymentStatus after)
    {
        var order = OrderIn(status, method, before);

        order.Cancel(CancellationActor.Admin, "Hết hàng thực tế", Later);

        order.Status.Should().Be(OrderStatus.Cancelled);
        order.PaymentStatus.Should().Be(after);
        order.CancelledAt.Should().Be(Later);
    }

    [Theory]
    [InlineData(OrderStatus.Shipping)]
    [InlineData(OrderStatus.Completed)]
    [InlineData(OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Expired)]
    public void Cancel_AnyActorOnNonCancellableStatus_Throws(OrderStatus status)
    {
        foreach (var actor in Enum.GetValues<CancellationActor>())
        {
            var order = Cod(status);

            var act = () => order.Cancel(actor, null, Later);

            act.Should().Throw<DomainException>();
            order.Status.Should().Be(status);
            order.CancelledAt.Should().BeNull();
        }
    }

    [Fact]
    public void Cancel_Twice_SecondThrowsAndKeepsFirstCancellation()
    {
        var order = Cod(OrderStatus.Processing);
        order.Cancel(CancellationActor.Admin, "Lần một", Now);

        var act = () => order.Cancel(CancellationActor.Admin, "Lần hai", Later);

        act.Should().Throw<DomainException>();
        order.CancelReason.Should().Be("Lần một");
        order.CancelledAt.Should().Be(Now);
    }

    [Fact]
    public void Cancel_ReasonTooLong_Throws() =>
        FluentActions.Invoking(() => Cod(OrderStatus.Processing)
                .Cancel(CancellationActor.Customer, new string('a', Order.CancelReasonMaxLength + 1), Later))
            .Should().Throw<DomainException>();

    // ---- Shipping ----

    [Fact]
    public void MarkShipping_FromProcessing_MovesToShipping()
    {
        var order = Cod(OrderStatus.Processing);

        order.MarkShipping(Later);

        order.Status.Should().Be(OrderStatus.Shipping);
        order.UpdatedAt.Should().Be(Later);
    }

    [Theory]
    [InlineData(OrderStatus.Pending)]
    [InlineData(OrderStatus.Shipping)]
    [InlineData(OrderStatus.Completed)]
    [InlineData(OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Expired)]
    public void MarkShipping_FromAnyOtherStatus_Throws(OrderStatus status)
    {
        var order = Cod(status);

        var act = () => order.MarkShipping(Later);

        act.Should().Throw<DomainException>();
        order.Status.Should().Be(status);
    }

    // ---- Completed ----

    [Fact]
    public void Complete_CodFromShipping_CompletesAndBecomesPaid()
    {
        var order = Cod(OrderStatus.Shipping);

        order.Complete(Later);

        order.Status.Should().Be(OrderStatus.Completed);
        order.PaymentStatus.Should().Be(PaymentStatus.Paid);
        order.PaidAt.Should().Be(Later);
    }

    [Fact]
    public void Complete_VnPayFromShipping_KeepsOriginalPaidAt()
    {
        var order = VnPay(OrderStatus.Shipping, PaymentStatus.Paid);

        order.Complete(Later);

        order.Status.Should().Be(OrderStatus.Completed);
        order.PaymentStatus.Should().Be(PaymentStatus.Paid);
        order.PaidAt.Should().BeNull();
    }

    [Theory]
    [InlineData(OrderStatus.Pending)]
    [InlineData(OrderStatus.Processing)]
    [InlineData(OrderStatus.Completed)]
    [InlineData(OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Expired)]
    public void Complete_FromAnyOtherStatus_Throws(OrderStatus status)
    {
        var order = Cod(status);

        var act = () => order.Complete(Later);

        act.Should().Throw<DomainException>();
        order.Status.Should().Be(status);
        order.PaymentStatus.Should().Be(PaymentStatus.Unpaid);
    }

    [Fact]
    public void FullHappyPath_ProcessingToShippingToCompleted()
    {
        var order = Cod(OrderStatus.Processing);

        order.MarkShipping(Now.AddHours(1));
        order.Complete(Now.AddHours(2));

        order.Status.Should().Be(OrderStatus.Completed);
        order.Invoking(o => o.Cancel(CancellationActor.Admin, null, Now.AddHours(3))).Should().Throw<DomainException>();
    }
}
