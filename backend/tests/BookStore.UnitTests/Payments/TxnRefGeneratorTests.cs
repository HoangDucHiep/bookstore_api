using System.Net;
using BookStore.Api.Security;
using BookStore.Application.Payments;
using BookStore.Domain.Common;
using BookStore.Domain.Orders;
using BookStore.Infrastructure.VnPay;
using FluentAssertions;

namespace BookStore.UnitTests.Payments;

public class TxnRefGeneratorTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 17, 0, 0, DateTimeKind.Utc); // 00:00:00 ngày 29 giờ VN

    [Fact]
    public void Generate_UsesCompactOrderNumberVietnamTimestampAndRandomSuffix()
    {
        var txnRef = TxnRefGenerator.Generate("BK20261128-0001", Now);

        txnRef.Should().MatchRegex("^BK202611280001" + "20261129000000" + "[0-9A-F]{16}$");
    }

    [Fact]
    public void Generate_SameOrderSameSecond_StillDiffers()
    {
        var refs = Enumerable.Range(0, 200).Select(_ => TxnRefGenerator.Generate("BK20261128-0001", Now)).ToList();

        refs.Distinct().Should().HaveCount(refs.Count);
    }

    [Fact]
    public void Generate_IsAlphanumericAndWithinVnPayLimit()
    {
        var txnRef = TxnRefGenerator.Generate("BK20261128-12345", Now);

        txnRef.Should().MatchRegex("^[A-Za-z0-9]+$");
        txnRef.Length.Should().BeLessThanOrEqualTo(PaymentTransaction.TxnRefMaxLength);
    }
}
