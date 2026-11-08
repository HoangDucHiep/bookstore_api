using BookStore.Domain.Common;
using BookStore.Domain.Coupons;
using FluentAssertions;

namespace BookStore.UnitTests.Coupons;

public class CouponTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Start = Now;
    private static readonly DateTime End = Now.AddDays(30);

    private static Coupon NewCoupon(string code = "  sale10 ", CouponType type = CouponType.Percent, decimal value = 10, decimal? max = null) =>
        Coupon.Create(code, type, value, 0, max, null, 1, Start, End, true, Now);

    [Fact]
    public void Create_NormalizesCodeToTrimmedUpperCase() =>
        NewCoupon("  sale10 ").Code.Should().Be("SALE10");

    [Theory]
    [InlineData(" abc ", "ABC")]
    [InlineData("Tet-2027", "TET-2027")]
    public void Normalize_TrimsAndUppercases(string input, string expected) =>
        CouponCode.Normalize(input).Should().Be(expected);

    [Fact]
    public void Create_PercentOutOfRange_Throws()
    {
        var act = () => NewCoupon(value: 101);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_MaxDiscountOnFixed_Throws()
    {
        var act = () => NewCoupon(type: CouponType.FixedAmount, value: 50_000, max: 10_000);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_FractionalValue_Throws()
    {
        var act = () => NewCoupon(type: CouponType.FixedAmount, value: 50_000.5m);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_ExpiryNotAfterStart_Throws()
    {
        var act = () => Coupon.Create("ABC", CouponType.Percent, 10, 0, null, null, 0, Start, Start, true, Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void SoftDelete_MarksDeletedAndInactive()
    {
        var coupon = NewCoupon();

        coupon.SoftDelete(Now.AddDays(1));

        coupon.IsDeleted.Should().BeTrue();
        coupon.IsActive.Should().BeFalse();
        coupon.DeletedAt.Should().Be(Now.AddDays(1));
    }
}
