namespace BookStore.Domain.Coupons;

/// <summary>
/// Tính tiền giảm của coupon (COUP-4), thuần túy, không I/O.
/// Kết quả luôn là số đồng nguyên, không âm và không vượt subtotal.
/// </summary>
public static class DiscountCalculator
{
    public static decimal Calculate(CouponType type, decimal value, decimal? maxDiscountAmount, decimal subtotal)
    {
        if (subtotal <= 0 || value <= 0)
            return 0m;

        var discount = type switch
        {
            // Làm tròn xuống tới đồng, rồi mới chặn trần.
            CouponType.Percent => Math.Floor(subtotal * value / 100m),
            CouponType.FixedAmount => Math.Floor(value),
            _ => 0m,
        };

        if (type == CouponType.Percent && maxDiscountAmount is { } cap)
            discount = Math.Min(discount, Math.Max(cap, 0m));

        return Math.Max(0m, Math.Min(discount, Math.Floor(subtotal)));
    }
}
