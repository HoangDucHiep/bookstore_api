namespace BookStore.Api.Middleware;

/// <summary>
/// Gắn các HTTP security header cơ bản cho mọi response; giữ CSP phù hợp cho Swagger ở Development
/// và không cản trở phục vụ ảnh tĩnh từ <c>/uploads</c>.
/// </summary>
public class SecurityHeadersMiddleware(RequestDelegate next, IHostEnvironment environment)
{
    private const string ApiCsp = "default-src 'none'; frame-ancestors 'none'";
    private const string SwaggerCsp =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; frame-ancestors 'none'";

    public Task InvokeAsync(HttpContext context)
    {
        // OnStarting giữ nguyên các header bảo mật kể cả khi ExceptionHandler xóa header response khi xảy ra lỗi.
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            headers["Content-Security-Policy"] =
                environment.IsDevelopment() && context.Request.Path.StartsWithSegments("/swagger")
                    ? SwaggerCsp
                    : ApiCsp;
            return Task.CompletedTask;
        });

        return next(context);
    }
}
