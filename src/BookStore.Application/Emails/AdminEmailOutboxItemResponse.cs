using BookStore.Domain.Email;

namespace BookStore.Application.Emails;

/// <summary>
/// Một email trong outbox cho Admin theo dõi việc gửi. Cố ý không có Body: body chứa link có token
/// xác nhận email và đặt lại mật khẩu, lộ ra là chiếm được tài khoản.
/// </summary>
public record AdminEmailOutboxItemResponse(
    Guid Id,
    string ToEmail,
    string Subject,
    string TemplateName,
    EmailStatus Status,
    int RetryCount,
    string? LastError,
    DateTime ScheduledAt,
    DateTime? SentAt);
