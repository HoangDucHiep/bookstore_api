using BookStore.Domain.Coupons;

namespace BookStore.Application.Coupons;

/// <summary>
/// Dữ liệu tạo/sửa coupon. Tiền là số đồng nguyên. <see cref="UsageLimit"/> null = không giới hạn;
/// <see cref="PerUserLimit"/> 0 = không giới hạn theo user. <see cref="MaxDiscountAmount"/> chỉ cho loại Percent.
/// </summary>
public record CouponRequest(
    string Code,
    CouponType Type,
    decimal Value,
    decimal MinOrderAmount,
    decimal? MaxDiscountAmount,
    int? UsageLimit,
    int PerUserLimit,
    DateTimeOffset StartsAt,
    DateTimeOffset ExpiresAt,
    bool IsActive);
