using System.Net;
using BookStore.Api.Security;
using BookStore.Application.Payments;
using BookStore.Domain.Common;
using BookStore.Domain.Orders;
using BookStore.Infrastructure.VnPay;
using FluentAssertions;

namespace BookStore.UnitTests.Payments;

public class PaymentTransactionTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 3, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void CreateVnPayAttempt_SetsPendingAttemptWithSnapshotAmount()
    {
        var orderId = Guid.NewGuid();

        var attempt = PaymentTransaction.CreateVnPayAttempt(orderId, "BK202611280001X", 230_000m, Now);

        attempt.OrderId.Should().Be(orderId);
        attempt.Provider.Should().Be("VNPay");
        attempt.TxnRef.Should().Be("BK202611280001X");
        attempt.Amount.Should().Be(230_000m);
        attempt.Status.Should().Be(PaymentTransactionStatus.Pending);
        attempt.CreatedAt.Should().Be(Now);
    }

    [Theory]
    [InlineData("", 1000)]
    [InlineData("TXN", 0)]
    [InlineData("TXN", -1)]
    [InlineData("TXN", 1000.5)]
    public void CreateVnPayAttempt_InvalidInput_Throws(string txnRef, double amount)
    {
        var act = () => PaymentTransaction.CreateVnPayAttempt(Guid.NewGuid(), txnRef, (decimal)amount, Now);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void CreateVnPayAttempt_TxnRefOver100Chars_Throws()
    {
        var act = () => PaymentTransaction.CreateVnPayAttempt(Guid.NewGuid(), new string('A', 101), 1000m, Now);

        act.Should().Throw<DomainException>();
    }
}
