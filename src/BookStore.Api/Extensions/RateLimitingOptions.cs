namespace BookStore.Api.Extensions;

/// <summary>Cấu hình section <c>RateLimiting</c>.</summary>
public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    /// <summary>Đặt <c>false</c> để tắt toàn bộ rate limiting (chỉ Development/Testing).</summary>
    public bool Enabled { get; set; } = true;

    public int AuthPermitLimit { get; set; } = 5;

    /// <summary>0 = tắt global limiter (chỉ Development/Testing).</summary>
    public int GlobalPermitLimit { get; set; } = 100;

    public int CouponValidatePermitLimit { get; set; } = 10;

    public bool GlobalLimiterDisabled => !Enabled || GlobalPermitLimit == 0;

    public bool AuthLimiterDisabled => !Enabled;
}
