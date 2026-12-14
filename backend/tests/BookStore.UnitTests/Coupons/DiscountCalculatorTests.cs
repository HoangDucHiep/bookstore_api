using BookStore.Domain.Coupons;
using FluentAssertions;

namespace BookStore.UnitTests.Coupons;

public class DiscountCalculatorTests
{
    [Theory]
    [InlineData(10, 199_999, 19_999)] // 19_999.9 -> làm tròn xuống
    [InlineData(15, 100_001, 15_000)] // 15_000.15 -> làm tròn xuống
    [InlineData(33, 100, 33)]
    [InlineData(1, 99, 0)]
    [InlineData(100, 250_000, 250_000)]
    public void Calculate_Percent_FloorsToWholeDong(decimal percent, decimal subtotal, decimal expected) =>
        DiscountCalculator.Calculate(CouponType.Percent, percent, null, subtotal).Should().Be(expected);

    [Fact]
    public void Calculate_Percent_CappedByMaxDiscountAmount() =>
        DiscountCalculator.Calculate(CouponType.Percent, 50, 30_000, 200_000).Should().Be(30_000);

    [Fact]
    public void Calculate_Percent_BelowCap_KeepsComputedValue() =>
        DiscountCalculator.Calculate(CouponType.Percent, 10, 30_000, 200_000).Should().Be(20_000);

    [Fact]
    public void Calculate_Percent_FloorsBeforeApplyingCap() =>
        DiscountCalculator.Calculate(CouponType.Percent, 10, 20_000, 199_999).Should().Be(19_999);

    [Fact]
    public void Calculate_Fixed_ReturnsValueWhenBelowSubtotal() =>
        DiscountCalculator.Calculate(CouponType.FixedAmount, 50_000, null, 200_000).Should().Be(50_000);

    [Fact]
    public void Calculate_Fixed_NeverExceedsSubtotal() =>
        DiscountCalculator.Calculate(CouponType.FixedAmount, 500_000, null, 120_000).Should().Be(120_000);

    [Fact]
    public void Calculate_Fixed_IgnoresMaxDiscountAmount() =>
        DiscountCalculator.Calculate(CouponType.FixedAmount, 50_000, 10_000, 200_000).Should().Be(50_000);

    [Theory]
    [InlineData(CouponType.Percent)]
    [InlineData(CouponType.FixedAmount)]
    public void Calculate_ZeroSubtotal_ReturnsZero(CouponType type) =>
        DiscountCalculator.Calculate(type, 10, null, 0).Should().Be(0);

    [Theory]
    [InlineData(CouponType.Percent)]
    [InlineData(CouponType.FixedAmount)]
    public void Calculate_NegativeSubtotal_ReturnsZero(CouponType type) =>
        DiscountCalculator.Calculate(type, 10, null, -100_000).Should().Be(0);

    [Theory]
    [InlineData(CouponType.Percent, 0)]
    [InlineData(CouponType.Percent, -10)]
    [InlineData(CouponType.FixedAmount, 0)]
    [InlineData(CouponType.FixedAmount, -50_000)]
    public void Calculate_NonPositiveValue_ReturnsZero(CouponType type, decimal value) =>
        DiscountCalculator.Calculate(type, value, null, 100_000).Should().Be(0);

    [Fact]
    public void Calculate_NegativeCap_NeverReturnsNegative() =>
        DiscountCalculator.Calculate(CouponType.Percent, 10, -5, 100_000).Should().Be(0);

    [Fact]
    public void Calculate_LargeValues_StaysExact()
    {
        var subtotal = 999_999_999_999m;

        DiscountCalculator.Calculate(CouponType.Percent, 99, null, subtotal).Should().Be(989_999_999_999m);
        DiscountCalculator.Calculate(CouponType.FixedAmount, 999_999_999_999m, null, subtotal).Should().Be(subtotal);
    }
}
