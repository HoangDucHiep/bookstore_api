namespace BookStore.Application.Coupons;

/// <summary>Mã lý do (ổn định, máy đọc được) khi coupon không dùng được.</summary>
public static class CouponRejectionReasons
{
    public const string NotFound = "NotFound";
    public const string Inactive = "Inactive";
    public const string NotStarted = "NotStarted";
    public const string Expired = "Expired";
    public const string UsageLimitReached = "UsageLimitReached";
    public const string PerUserLimitReached = "PerUserLimitReached";
    public const string BelowMinOrderAmount = "BelowMinOrderAmount";
    public const string EmptyCart = "EmptyCart";
}
