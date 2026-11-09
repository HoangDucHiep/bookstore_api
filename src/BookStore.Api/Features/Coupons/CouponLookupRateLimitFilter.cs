using BookStore.Application.Common.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace BookStore.Api.Features.Coupons;

/// <summary>
/// Áp hạn mức dò coupon cho action. Action có tham số <c>couponCode</c> (xem giỏ) chỉ bị giới hạn khi thực sự truyền mã,
/// nên xem giỏ thường không bị ảnh hưởng. Vượt hạn mức trả 429 ProblemDetails.
/// </summary>
public class CouponLookupRateLimitFilter(CouponLookupLimiter limiter, ICurrentUser currentUser) : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context)
    {
        var hasCouponParameter = context.ActionDescriptor.Parameters.Any(p => p.Name == "couponCode");
        context.ActionArguments.TryGetValue("couponCode", out var code);
        if (hasCouponParameter && string.IsNullOrWhiteSpace(code as string))
            return;

        var key = currentUser.UserId is { } id
            ? $"user:{id}"
            : $"ip:{context.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";
        if (limiter.TryAcquire(key))
            return;

        context.Result = new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = "Quá nhiều yêu cầu",
            Detail = "Bạn kiểm tra mã giảm giá quá nhanh, vui lòng thử lại sau ít phút.",
            Extensions = { ["traceId"] = context.HttpContext.TraceIdentifier },
        })
        {
            StatusCode = StatusCodes.Status429TooManyRequests,
            ContentTypes = { "application/problem+json" },
        };
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
