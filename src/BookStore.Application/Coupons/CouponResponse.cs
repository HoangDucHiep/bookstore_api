using BookStore.Domain.Coupons;

namespace BookStore.Application.Coupons;

public record CouponResponse(
    Guid Id,
    string Code,
    CouponType Type,
    decimal Value,
    decimal MinOrderAmount,
    decimal? MaxDiscountAmount,
    int? UsageLimit,
    int UsedCount,
    int PerUserLimit,
    DateTime StartsAt,
    DateTime ExpiresAt,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt);
