using System.Threading.RateLimiting;

namespace BookStore.Api.Features.Coupons;

/// <summary>
/// Giới hạn số lần dò mã coupon (validate và preview trong giỏ dùng chung một hạn mức) để chặn đoán mã.
/// Mặc định 10 lượt/phút, chỉnh qua <c>RateLimiting:CouponValidatePermitLimit</c>.
/// </summary>
public sealed class CouponLookupLimiter(IConfiguration config) : IDisposable
{
    private readonly PartitionedRateLimiter<string> _limiter = PartitionedRateLimiter.Create<string, string>(key =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = config.GetValue("RateLimiting:CouponValidatePermitLimit", 10),
            Window = TimeSpan.FromMinutes(1),
        }));

    /// <summary>Thử lấy một lượt cho <paramref name="key"/> (user id, hoặc IP khi chưa đăng nhập).</summary>
    public bool TryAcquire(string key)
    {
        using var lease = _limiter.AttemptAcquire(key);
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
