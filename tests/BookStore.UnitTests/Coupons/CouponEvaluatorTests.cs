using BookStore.Application.Common.Interfaces;
using BookStore.Application.Coupons;
using BookStore.Domain.Coupons;
using FluentAssertions;

namespace BookStore.UnitTests.Coupons;

public class CouponEvaluatorTests
{
    private sealed class FakeClock(DateTime utcNow) : IClock
    {
        public DateTime UtcNow { get; set; } = utcNow;
    }

    private static readonly DateTime Start = new(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime End = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly FakeClock _clock = new(new DateTime(2026, 11, 15, 0, 0, 0, DateTimeKind.Utc));

    private Coupon NewCoupon(
        bool isActive = true, decimal minOrder = 0, int? usageLimit = null, int perUserLimit = 0,
        CouponType type = CouponType.Percent, decimal value = 10, decimal? max = null) =>
        Coupon.Create("SALE", type, value, minOrder, max, usageLimit, perUserLimit, Start, End, isActive, _clock.UtcNow);

    private CouponEvaluation Evaluate(Coupon coupon, decimal subtotal = 200_000, int userUsage = 0) =>
        CouponEvaluator.Evaluate(coupon, subtotal, userUsage, _clock.UtcNow);

    [Fact]
    public void Evaluate_ValidCoupon_ReturnsDiscount()
    {
        var result = Evaluate(NewCoupon());

        result.IsValid.Should().BeTrue();
        result.Discount.Should().Be(20_000);
        result.Reason.Should().BeNull();
    }

    [Fact]
    public void Evaluate_Inactive_ReturnsInactive() =>
        Evaluate(NewCoupon(isActive: false)).Reason.Should().Be(CouponRejectionReasons.Inactive);

    [Fact]
    public void Evaluate_BeforeStart_ReturnsNotStarted()
    {
        _clock.UtcNow = Start.AddSeconds(-1);
        Evaluate(NewCoupon()).Reason.Should().Be(CouponRejectionReasons.NotStarted);
    }

    [Fact]
    public void Evaluate_AtStart_IsValid()
    {
        _clock.UtcNow = Start;
        Evaluate(NewCoupon()).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_AtOrAfterExpiry_ReturnsExpired()
    {
        _clock.UtcNow = End;
        Evaluate(NewCoupon()).Reason.Should().Be(CouponRejectionReasons.Expired);
    }

    [Fact]
    public void Evaluate_UsageLimitReached_ReturnsUsageLimitReached()
    {
        // UsedCount chỉ được tăng bởi checkout; với limit 0 coupon coi như hết lượt ngay từ đầu.
        var coupon = NewCoupon(usageLimit: 0);

        Evaluate(coupon).Reason.Should().Be(CouponRejectionReasons.UsageLimitReached);
    }

    [Fact]
    public void Evaluate_NoUsageLimit_IsNotLimited() =>
        Evaluate(NewCoupon(usageLimit: null)).IsValid.Should().BeTrue();

    [Fact]
    public void Evaluate_PerUserLimitReached_ReturnsPerUserLimitReached() =>
        Evaluate(NewCoupon(perUserLimit: 2), userUsage: 2).Reason.Should().Be(CouponRejectionReasons.PerUserLimitReached);

    [Fact]
    public void Evaluate_BelowPerUserLimit_IsValid() =>
        Evaluate(NewCoupon(perUserLimit: 2), userUsage: 1).IsValid.Should().BeTrue();

    [Fact]
    public void Evaluate_ZeroPerUserLimit_MeansUnlimited() =>
        Evaluate(NewCoupon(perUserLimit: 0), userUsage: 50).IsValid.Should().BeTrue();

    [Fact]
    public void Evaluate_BelowMinOrderAmount_ReturnsBelowMinOrderAmount() =>
        Evaluate(NewCoupon(minOrder: 300_000), subtotal: 299_999).Reason.Should().Be(CouponRejectionReasons.BelowMinOrderAmount);

    [Fact]
    public void Evaluate_ExactlyMinOrderAmount_IsValid() =>
        Evaluate(NewCoupon(minOrder: 200_000), subtotal: 200_000).IsValid.Should().BeTrue();

    [Fact]
    public void Evaluate_RejectedResult_HasVietnameseMessageAndZeroDiscount()
    {
        var result = Evaluate(NewCoupon(isActive: false));

        result.Discount.Should().Be(0);
        result.Message.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Evaluate_ZeroSubtotal_ReturnsEmptyCart()
    {
        var result = Evaluate(NewCoupon(), subtotal: 0);

        result.IsValid.Should().BeFalse();
        result.Reason.Should().Be(CouponRejectionReasons.EmptyCart);
        result.Message.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Evaluate_MultipleProblems_ReportsInactiveFirst()
    {
        _clock.UtcNow = End.AddDays(1);
        Evaluate(NewCoupon(isActive: false, minOrder: 1_000_000)).Reason.Should().Be(CouponRejectionReasons.Inactive);
    }
}
