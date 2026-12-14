namespace BookStore.Domain.Coupons;

/// <summary>Chuẩn hóa mã coupon (trim + chữ hoa) ở mọi nơi tạo, sửa và tra cứu để mã chữ thường vẫn khớp.</summary>
public static class CouponCode
{
    public static string Normalize(string? code) => (code ?? "").Trim().ToUpperInvariant();
}
