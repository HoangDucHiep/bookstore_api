using BookStore.Application.Common.Exceptions;
using BookStore.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.ErrorHandling;

/// <summary>Map exception nghiệp vụ có kiểu sang ProblemDetails; mọi lỗi khác thành 500 chung chung.</summary>
public class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    IHostEnvironment environment,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            ValidationException => (StatusCodes.Status400BadRequest, "Dữ liệu không hợp lệ."),
            UnauthorizedException => (StatusCodes.Status401Unauthorized, "Chưa xác thực."),
            NotFoundException => (StatusCodes.Status404NotFound, "Không tìm thấy tài nguyên."),
            ForbiddenException => (StatusCodes.Status403Forbidden, "Không đủ quyền thực hiện."),
            ConflictException => (StatusCodes.Status409Conflict, "Xung đột dữ liệu."),
            BusinessRuleException or DomainException => (StatusCodes.Status422UnprocessableEntity, "Vi phạm quy tắc nghiệp vụ."),
            ServiceUnavailableException => (StatusCodes.Status503ServiceUnavailable, "Dịch vụ tạm thời không khả dụng."),
            BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } => (StatusCodes.Status413PayloadTooLarge, "Dữ liệu gửi lên quá lớn."),
            _ => (StatusCodes.Status500InternalServerError, "Lỗi hệ thống."),
        };

        if (status >= 500 && exception is not ServiceUnavailableException)
            logger.LogError(exception, "Lỗi không xử lý được: {Path}", httpContext.Request.Path);
        else
            logger.LogInformation("Lỗi nghiệp vụ {ExceptionType}: {Message}", exception.GetType().Name, exception.Message);

        // Lỗi 500 chỉ lộ chi tiết khi chạy Development; production luôn trả thông điệp chung.
        // ServiceUnavailableException có thông điệp do ta viết (không chứa chi tiết nội bộ) nên luôn được trả.
        var detail = status >= 500 && exception is not ServiceUnavailableException
            ? (environment.IsDevelopment() ? exception.ToString() : "Đã xảy ra lỗi ngoài ý muốn.")
            : exception.Message;

        ProblemDetails problem = exception is ValidationException validation
            ? new ValidationProblemDetails(validation.Errors) { Status = status, Title = title, Detail = detail }
            : new ProblemDetails { Status = status, Title = title, Detail = detail };

        if (exception is IProblemExtensions withExtensions)
        {
            foreach (var (key, value) in withExtensions.Extensions)
                problem.Extensions[key] = value;
        }

        httpContext.Response.StatusCode = status;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problem,
        });
    }
}
