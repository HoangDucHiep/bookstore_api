using System.Globalization;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BookStore.Api.Extensions;

/// <summary>Xử lý request bị rate limiter từ chối: trả 429 ProblemDetails kèm <c>Retry-After</c>.</summary>
public static class RateLimitRejectedHandler
{
    private const string Title = "Quá nhiều yêu cầu";
    private const string Detail = "Bạn gửi quá nhiều yêu cầu, vui lòng thử lại sau ít phút.";

    public static async ValueTask HandleAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var httpContext = context.HttpContext;
        httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;

        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            var seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
            httpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        }

        var problemDetails = new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = Title,
            Detail = Detail,
        };

        var problemDetailsService = httpContext.RequestServices.GetService<IProblemDetailsService>();
        if (problemDetailsService is not null &&
            await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = problemDetails,
            }))
        {
            return;
        }

        // Dự phòng: không để body rỗng khi IProblemDetailsService vắng hoặc từ chối ghi.
        problemDetails.Extensions["traceId"] = httpContext.TraceIdentifier;
        httpContext.Response.ContentType = "application/problem+json";
        await JsonSerializer.SerializeAsync(httpContext.Response.Body, problemDetails, cancellationToken: cancellationToken);
    }
}
