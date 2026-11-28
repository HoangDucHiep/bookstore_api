using BookStore.Domain.Common;
using BookStore.Domain.Orders;
using FluentAssertions;

namespace BookStore.UnitTests.Payments;

public class PaymentResultDomainTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 3, 0, 0, DateTimeKind.Utc);
    private static readonly ShippingAddressSnapshot Address =
        new("Nguyễn An", "0901234567", "Hà Nội", "Cầu Giấy", "Dịch Vọng", "1 Xuân Thủy");
    private static readonly OrderLine[] Lines = [new(Guid.NewGuid(), "Dế Mèn", 100_000m, 2)];

    private static Order VnPayOrder() =>
        Order.PlaceVnPay(Guid.NewGuid(), Lines, 0m, 30_000m, null, null, Address, null, Now, Now.AddMinutes(15));

    private static PaymentTransaction Attempt() => PaymentTransaction.CreateVnPayAttempt(Guid.NewGuid(), "BK1", 230_000m, Now);

    [Fact]
    public void MarkPaid_PendingVnPayOrder_BecomesProcessingAndPaid()
    {
        var order = VnPayOrder();

        order.MarkPaid(Now.AddMinutes(2));

        order.Status.Should().Be(OrderStatus.Processing);
        order.PaymentStatus.Should().Be(PaymentStatus.Paid);
        order.PaidAt.Should().Be(Now.AddMinutes(2));
    }

    [Fact]
    public void MarkPaid_CalledTwice_Throws()
    {
        var order = VnPayOrder();
        order.MarkPaid(Now);

        var act = () => order.MarkPaid(Now);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void MarkPaid_CodOrder_Throws()
    {
        var order = Order.PlaceCod(Guid.NewGuid(), Lines, 0m, 0m, null, null, Address, null, Now);

        var act = () => order.MarkPaid(Now);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void RecordLatePayment_CancelledOrder_KeepsCancelledAndMarksPaid()
    {
        var order = VnPayOrder();
        order.Cancel(CancellationActor.Customer, "doi y", Now);

        order.RecordLatePayment(Now.AddMinutes(1));

        order.Status.Should().Be(OrderStatus.Cancelled);
        order.PaymentStatus.Should().Be(PaymentStatus.Paid);
        order.PaidAt.Should().Be(Now.AddMinutes(1));
    }

    [Fact]
    public void RecordLatePayment_PendingOrder_Throws()
    {
        var act = () => VnPayOrder().RecordLatePayment(Now);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void MarkSucceeded_PendingAttempt_StoresProviderResult()
    {
        var attempt = Attempt();

        attempt.MarkSucceeded("14123456", "00", "NCB", Now, "{}");

        attempt.Status.Should().Be(PaymentTransactionStatus.Succeeded);
        attempt.ProviderTransactionNo.Should().Be("14123456");
        attempt.ResponseCode.Should().Be("00");
        attempt.BankCode.Should().Be("NCB");
        attempt.PayDate.Should().Be(Now);
        attempt.RawData.Should().Be("{}");
    }

    [Fact]
    public void MarkFailed_PendingAttempt_StoresFailure()
    {
        var attempt = Attempt();

        attempt.MarkFailed(null, "24", null, null, "{\"a\":1}");

        attempt.Status.Should().Be(PaymentTransactionStatus.Failed);
        attempt.ResponseCode.Should().Be("24");
        attempt.ProviderTransactionNo.Should().BeNull();
    }

    [Fact]
    public void MarkSucceeded_AlreadyCompleted_Throws()
    {
        var attempt = Attempt();
        attempt.MarkFailed(null, "24", null, null, "{}");

        var act = () => attempt.MarkSucceeded(null, "00", null, null, "{}");

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void RecordRawData_CompletedAttempt_KeepsOriginalData()
    {
        var attempt = Attempt();
        attempt.MarkSucceeded(null, "00", null, null, "original");

        attempt.RecordRawData("later");

        attempt.RawData.Should().Be("original");
    }

    [Fact]
    public void RecordRawData_PendingAttempt_KeepsStatusPending()
    {
        var attempt = Attempt();

        attempt.RecordRawData("rejected");

        attempt.RawData.Should().Be("rejected");
        attempt.Status.Should().Be(PaymentTransactionStatus.Pending);
    }
}
