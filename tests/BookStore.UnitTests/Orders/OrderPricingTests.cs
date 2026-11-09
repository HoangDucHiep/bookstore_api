using BookStore.Application.Orders;
using BookStore.Domain.Coupons;
using FluentAssertions;

namespace BookStore.UnitTests.Orders;

public class OrderPricingTests
{
    private static readonly ShippingOptions Shipping = new() { Fee = 30_000m, FreeThreshold = 300_000m };

    [Fact]
    public void Calculate_BelowThreshold_AddsShippingFee()
    {
        var totals = OrderPricing.Calculate(299_999m, 0m, Shipping);

        totals.Should().Be(new OrderTotals(299_999m, 0m, 30_000m, 329_999m));
    }

    [Fact]
    public void Calculate_ExactlyAtThreshold_ShippingIsFree()
    {
        var totals = OrderPricing.Calculate(300_000m, 0m, Shipping);

        totals.ShippingFee.Should().Be(0m);
        totals.Total.Should().Be(300_000m);
    }

    [Fact]
    public void Calculate_DiscountPushesBooksBelowThreshold_ShippingIsCharged()
    {
        // PRD: ngưỡng miễn phí ship xét trên tạm tính SAU giảm.
        var totals = OrderPricing.Calculate(320_000m, 40_000m, Shipping);

        totals.ShippingFee.Should().Be(30_000m);
        totals.Total.Should().Be(320_000m - 40_000m + 30_000m);
    }

    [Fact]
    public void Calculate_DiscountDoesNotReduceShippingFee()
    {
        var totals = OrderPricing.Calculate(100_000m, 100_000m, Shipping);

        totals.Discount.Should().Be(100_000m);
        totals.ShippingFee.Should().Be(30_000m);
        totals.Total.Should().Be(30_000m);
    }

    [Theory]
    [InlineData(10, 199_999, 19_999)] // 19_999.9 -> làm tròn xuống
    [InlineData(50, 400_000, 100_000)] // chạm trần MaxDiscountAmount
    public void Calculate_WithPercentCoupon_FloorsAndCapsBeforeTotals(decimal percent, decimal subtotal, decimal expectedDiscount)
    {
        var discount = DiscountCalculator.Calculate(CouponType.Percent, percent, 100_000m, subtotal);

        var totals = OrderPricing.Calculate(subtotal, discount, Shipping);

        discount.Should().Be(expectedDiscount);
        totals.Total.Should().Be(subtotal - expectedDiscount + totals.ShippingFee);
    }

    [Fact]
    public void Calculate_DiscountAboveSubtotal_Throws()
    {
        var act = () => OrderPricing.Calculate(100_000m, 100_001m, Shipping);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Calculate_ZeroThreshold_AlwaysFreeShipping()
    {
        var totals = OrderPricing.Calculate(0m, 0m, new ShippingOptions { Fee = 30_000m, FreeThreshold = 0m });

        totals.ShippingFee.Should().Be(0m);
    }

    [Theory]
    [InlineData("2026-11-27T16:59:59Z", "BK20261127-0001")] // 23:59:59 giờ VN
    [InlineData("2026-11-27T17:00:00Z", "BK20261128-0001")] // 00:00:00 giờ VN hôm sau
    public void Format_UsesVietnamDate(string utc, string expected)
    {
        var date = OrderNumberFormat.VietnamDate(DateTime.Parse(utc, null, System.Globalization.DateTimeStyles.AdjustToUniversal));

        OrderNumberFormat.Format(date, 1).Should().Be(expected);
    }

    [Theory]
    [InlineData(7, "BK20261127-0007")]
    [InlineData(9999, "BK20261127-9999")]
    [InlineData(10000, "BK20261127-10000")]
    public void Format_PadsSequenceToFourDigitsWithoutTruncating(int sequence, string expected) =>
        OrderNumberFormat.Format(new DateOnly(2026, 11, 27), sequence).Should().Be(expected);
}
