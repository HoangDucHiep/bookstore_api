namespace BookStore.Application.Coupons;

/// <summary>
/// Kết quả xem trước coupon trên subtotal của giỏ (chưa dùng coupon, không tăng UsedCount).
/// Hợp lệ: <see cref="IsValid"/> = true, <see cref="Reason"/> null. Không hợp lệ: <see cref="Reason"/> (mã ổn định) + <see cref="Message"/>, Discount = 0.
/// </summary>
public record CouponPreviewResponse(
    string CouponCode,
    bool IsValid,
    decimal Discount,
    decimal TotalAfterDiscount,
    string? Reason,
    string? Message);
