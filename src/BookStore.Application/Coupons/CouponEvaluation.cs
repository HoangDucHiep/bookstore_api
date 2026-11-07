namespace BookStore.Application.Coupons;

/// <summary>Kết quả đánh giá coupon: hợp lệ kèm số tiền giảm, hoặc <see cref="Reason"/> (xem <see cref="CouponRejectionReasons"/>) kèm thông điệp tiếng Việt.</summary>
public record CouponEvaluation(bool IsValid, decimal Discount, string? Reason, string? Message)
{
    public static CouponEvaluation Valid(decimal discount) => new(true, discount, null, null);

    public static CouponEvaluation Rejected(string reason, string message) => new(false, 0m, reason, message);
}
