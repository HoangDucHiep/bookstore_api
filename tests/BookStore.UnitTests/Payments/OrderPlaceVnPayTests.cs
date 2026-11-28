using System.Net;
using BookStore.Api.Security;
using BookStore.Application.Payments;
using BookStore.Domain.Common;
using BookStore.Domain.Orders;
using BookStore.Infrastructure.VnPay;
using FluentAssertions;

namespace BookStore.UnitTests.Payments;

public class OrderPlaceVnPayTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 3, 0, 0, DateTimeKind.Utc);
    private static readonly ShippingAddressSnapshot Address =
        new("Nguyễn An", "0901234567", "Hà Nội", "Cầu Giấy", "Dịch Vọng", "1 Xuân Thủy");

    private static readonly OrderLine[] Lines = [new(Guid.NewGuid(), "Dế Mèn", 100_000m, 2)];

    [Fact]
    public void PlaceVnPay_CreatesPendingUnpaidOrderWithFixedExpiry()
    {
        var order = Order.PlaceVnPay(Guid.NewGuid(), Lines, 0m, 30_000m, null, null, Address, null, Now, Now.AddMinutes(15));

        order.Status.Should().Be(OrderStatus.Pending);
        order.PaymentMethod.Should().Be(PaymentMethod.VNPay);
        order.PaymentStatus.Should().Be(PaymentStatus.Unpaid);
        order.ExpiresAt.Should().Be(Now.AddMinutes(15));
        order.Total.Should().Be(230_000m);
        order.PaidAt.Should().BeNull();
    }

    [Fact]
    public void PlaceCod_StillCreatesProcessingOrderWithoutExpiry()
    {
        var order = Order.PlaceCod(Guid.NewGuid(), Lines, 0m, 0m, null, null, Address, null, Now);

        order.Status.Should().Be(OrderStatus.Processing);
        order.PaymentMethod.Should().Be(PaymentMethod.COD);
        order.ExpiresAt.Should().BeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void PlaceVnPay_ExpiryNotAfterNow_Throws(int offsetMinutes)
    {
        var act = () => Order.PlaceVnPay(Guid.NewGuid(), Lines, 0m, 0m, null, null, Address, null, Now, Now.AddMinutes(offsetMinutes));

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void PlaceVnPay_SharesCommonRulesWithCod()
    {
        var act = () => Order.PlaceVnPay(Guid.NewGuid(), [], 0m, 0m, null, null, Address, null, Now, Now.AddMinutes(15));

        act.Should().Throw<DomainException>();
    }
}
