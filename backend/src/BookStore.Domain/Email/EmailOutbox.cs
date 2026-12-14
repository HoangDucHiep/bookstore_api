using BookStore.Domain.Common;

namespace BookStore.Domain.Email;

/// <summary>Một email chờ gửi, được ghi cùng transaction với nghiệp vụ tạo ra nó.</summary>
public class EmailOutbox
{
    public const int MaxRetries = 5;
    public const int MaxErrorLength = 2000;

    private EmailOutbox() { }

    public Guid Id { get; private set; }
    public string ToEmail { get; private set; } = "";
    public string Subject { get; private set; } = "";
    public string Body { get; private set; } = "";
    public string TemplateName { get; private set; } = "";
    public EmailStatus Status { get; private set; }
    public int RetryCount { get; private set; }
    public string? LastError { get; private set; }
    public DateTime ScheduledAt { get; private set; }
    public DateTime? SentAt { get; private set; }

    public static EmailOutbox Create(string toEmail, string subject, string body, string templateName, DateTime now) => new()
    {
        Id = Guid.NewGuid(),
        ToEmail = toEmail,
        Subject = subject,
        Body = body,
        TemplateName = templateName,
        Status = EmailStatus.Pending,
        ScheduledAt = now,
    };

    public void MarkSent(DateTime now)
    {
        EnsurePending();
        Status = EmailStatus.Sent;
        SentAt = now;
        LastError = null;
        // Body chứa link có token xác nhận/đặt lại mật khẩu; đã gửi xong thì không cần giữ lại.
        Body = "";
    }

    /// <summary>Ghi nhận lần gửi lỗi: hẹn gửi lại sau 2, 4, 8, 16 phút; lần thứ 5 thì chuyển Failed.</summary>
    public void RegisterFailure(string error, DateTime now)
    {
        EnsurePending();
        RetryCount++;
        LastError = error.Length <= MaxErrorLength ? error : error[..MaxErrorLength];

        if (RetryCount >= MaxRetries)
            Status = EmailStatus.Failed;
        else
            ScheduledAt = now.AddMinutes(Math.Pow(2, RetryCount));
    }

    private void EnsurePending()
    {
        if (Status != EmailStatus.Pending)
            throw new DomainException($"Email đã ở trạng thái {Status}, không thể cập nhật kết quả gửi.");
    }
}
