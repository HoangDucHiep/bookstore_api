using BookStore.Domain.Coupons;

namespace BookStore.Application.Coupons;

/// <summary>Kiểm tra điều kiện coupon (COUP-3) và tính giảm (COUP-4) trên dữ liệu đã nạp; thuần túy, không I/O.</summary>
public static class CouponEvaluator
{
    public static CouponEvaluation Evaluate(Coupon coupon, decimal subtotal, int userUsageCount, DateTime utcNow)
    {
        if (!coupon.IsActive)
            return CouponEvaluation.Rejected(CouponRejectionReasons.Inactive, "Mã giảm giá hiện không được kích hoạt.");
        if (utcNow < coupon.StartsAt)
            return CouponEvaluation.Rejected(CouponRejectionReasons.NotStarted, "Mã giảm giá chưa đến thời gian áp dụng.");
        if (utcNow >= coupon.ExpiresAt)
            return CouponEvaluation.Rejected(CouponRejectionReasons.Expired, "Mã giảm giá đã hết hạn.");
        if (coupon.UsageLimit is { } limit && coupon.UsedCount >= limit)
            return CouponEvaluation.Rejected(CouponRejectionReasons.UsageLimitReached, "Mã giảm giá đã hết lượt sử dụng.");
        if (coupon.PerUserLimit > 0 && userUsageCount >= coupon.PerUserLimit)
            return CouponEvaluation.Rejected(CouponRejectionReasons.PerUserLimitReached, "Bạn đã dùng hết số lượt cho phép của mã giảm giá này.");
        if (subtotal <= 0)
            return CouponEvaluation.Rejected(CouponRejectionReasons.EmptyCart, "Giỏ hàng trống hoặc không có sản phẩm hợp lệ để áp dụng mã giảm giá.");
        if (subtotal < coupon.MinOrderAmount)
            return CouponEvaluation.Rejected(CouponRejectionReasons.BelowMinOrderAmount,
                $"Đơn hàng chưa đạt giá trị tối thiểu {coupon.MinOrderAmount:N0}đ để dùng mã này.");

        return CouponEvaluation.Valid(
            DiscountCalculator.Calculate(coupon.Type, coupon.Value, coupon.MaxDiscountAmount, subtotal));
    }
}
