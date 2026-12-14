using System.Text.RegularExpressions;
using Serilog.Context;

namespace BookStore.Api.Middleware;

/// <summary>
/// Gán một correlation id cho mỗi request và dùng nó làm <c>TraceIdentifier</c>,
/// nên <c>traceId</c> trong ProblemDetails khớp với dòng log.
/// </summary>
public partial class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";

    // Chỉ nhận giá trị ngắn, an toàn để tránh log injection từ header client gửi.
    [GeneratedRegex("^[A-Za-z0-9-]{1,64}$")]
    private static partial Regex SafeId();

    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[HeaderName].ToString();
        var correlationId = SafeId().IsMatch(incoming) ? incoming : Guid.NewGuid().ToString("N");

        context.TraceIdentifier = correlationId;
        // OnStarting thay vì gán ngay: ExceptionHandler xóa header của response khi xử lý lỗi.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }
}
