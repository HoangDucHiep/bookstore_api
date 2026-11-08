using System.Threading.RateLimiting;
using BookStore.Api.Features.Auth;
using BookStore.Api.Features.Coupons;

namespace BookStore.Api.Extensions;

public static class RateLimitingExtensions
{
    /// <summary>Policy "auth": mặc định 5 request/phút/IP; chỉnh qua <c>RateLimiting:AuthPermitLimit</c>.</summary>
    public static IServiceCollection AddAppRateLimiting(this IServiceCollection services, IConfiguration config)
    {
        var permitLimit = config.GetValue("RateLimiting:AuthPermitLimit", 5);

        services.AddSingleton<CouponLookupLimiter>();
        services.AddScoped<CouponLookupRateLimitFilter>();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(RateLimitPolicies.Auth, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,
                        Window = TimeSpan.FromMinutes(1),
                    }));
        });
        return services;
    }
}
