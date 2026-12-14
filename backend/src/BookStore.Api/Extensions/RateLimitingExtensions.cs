using System.Threading.RateLimiting;
using BookStore.Api.Features.Auth;
using BookStore.Api.Features.Coupons;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace BookStore.Api.Extensions;

public static class RateLimitingExtensions
{
    /// <summary>
    /// Cấu hình rate limiting: policy <c>auth</c> (mặc định 5 req/phút/IP, chỉnh qua <c>RateLimiting:AuthPermitLimit</c>)
    /// và global limiter cho phần còn lại (mặc định 100 req/phút/user hoặc IP, chỉnh qua <c>RateLimiting:GlobalPermitLimit</c>).
    /// </summary>
    public static IServiceCollection AddAppRateLimiting(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<RateLimitingOptions>()
            .Bind(config.GetSection(RateLimitingOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<RateLimitingOptions>, RateLimitingOptionsValidator>();

        services.AddSingleton<CouponLookupLimiter>();
        services.AddScoped<CouponLookupRateLimitFilter>();

        services.AddRateLimiter(_ => { });
        services.AddOptions<RateLimiterOptions>().Configure<IOptions<RateLimitingOptions>>((options, rateLimiting) =>
        {
            var settings = rateLimiting.Value;
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = RateLimitRejectedHandler.HandleAsync;

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            {
                if (settings.GlobalLimiterDisabled)
                    return RateLimitPartition.GetNoLimiter("disabled");

                var key = ResolveUserOrIpPartitionKey(httpContext);
                return RateLimitPartition.GetFixedWindowLimiter(
                    key,
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.GlobalPermitLimit,
                        Window = TimeSpan.FromMinutes(1),
                    });
            });

            options.AddPolicy(RateLimitPolicies.Auth, httpContext =>
            {
                if (settings.AuthLimiterDisabled)
                    return RateLimitPartition.GetNoLimiter("disabled");

                return RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.AuthPermitLimit,
                        Window = TimeSpan.FromMinutes(1),
                    });
            });
        });
        return services;
    }

    private static string ResolveUserOrIpPartitionKey(HttpContext httpContext)
    {
        if (httpContext.User.Identity?.IsAuthenticated == true &&
            httpContext.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value is { Length: > 0 } userId)
        {
            return $"user:{userId}";
        }

        return $"ip:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";
    }
}
