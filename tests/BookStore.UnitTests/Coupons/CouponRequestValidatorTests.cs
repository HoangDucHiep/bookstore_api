using BookStore.Application.Coupons;
using BookStore.Domain.Coupons;
using FluentAssertions;

namespace BookStore.UnitTests.Coupons;

public class CouponRequestValidatorTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 28, 0, 0, 0, TimeSpan.Zero);

    private readonly CouponRequestValidator _validator = new();

    private static CouponRequest Valid(
        string code = "sale10", CouponType type = CouponType.Percent, decimal value = 10, decimal minOrder = 0,
        decimal? max = null, int? usageLimit = null, int perUserLimit = 1,
        DateTimeOffset? expiresAt = null) =>
        new(code, type, value, minOrder, max, usageLimit, perUserLimit, Start, expiresAt ?? Start.AddDays(7), true);

    private void ShouldFail(CouponRequest request, string property) =>
        _validator.Validate(request).Errors.Should().Contain(e => e.PropertyName == property);

    [Fact]
    public void Validate_ValidPercent_Passes() => _validator.Validate(Valid()).IsValid.Should().BeTrue();

    [Fact]
    public void Validate_ValidFixedWithoutCap_Passes() =>
        _validator.Validate(Valid(type: CouponType.FixedAmount, value: 50_000)).IsValid.Should().BeTrue();

    [Theory]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("has space")]
    [InlineData("bad!code")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456")]
    public void Validate_BadCode_Fails(string code) => ShouldFail(Valid(code: code), "Code");

    [Fact]
    public void Validate_CodeWithPaddingAndLowerCase_Passes() =>
        _validator.Validate(Valid(code: "  tet-2027 ")).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    [InlineData(10.5)]
    public void Validate_PercentOutOfRangeOrFractional_Fails(decimal value) => ShouldFail(Valid(value: value), "Value");

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1000.5)]
    public void Validate_FixedNonPositiveOrFractional_Fails(decimal value) =>
        ShouldFail(Valid(type: CouponType.FixedAmount, value: value), "Value");

    [Fact]
    public void Validate_MaxDiscountOnFixed_Fails() =>
        ShouldFail(Valid(type: CouponType.FixedAmount, value: 50_000, max: 10_000), "MaxDiscountAmount");

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(100.5)]
    public void Validate_BadMaxDiscountOnPercent_Fails(decimal max) => ShouldFail(Valid(max: max), "MaxDiscountAmount");

    [Fact]
    public void Validate_NegativeMinOrder_Fails() => ShouldFail(Valid(minOrder: -1), "MinOrderAmount");

    [Fact]
    public void Validate_FractionalMinOrder_Fails() => ShouldFail(Valid(minOrder: 10.5m), "MinOrderAmount");

    [Fact]
    public void Validate_NegativeUsageLimit_Fails() => ShouldFail(Valid(usageLimit: -1), "UsageLimit");

    [Fact]
    public void Validate_NegativePerUserLimit_Fails() => ShouldFail(Valid(perUserLimit: -1), "PerUserLimit");

    [Fact]
    public void Validate_ExpiresAtNotAfterStartsAt_Fails() => ShouldFail(Valid(expiresAt: Start), "ExpiresAt");

    [Fact]
    public void Validate_UndefinedType_Fails() => ShouldFail(Valid(type: (CouponType)99), "Type");
}
