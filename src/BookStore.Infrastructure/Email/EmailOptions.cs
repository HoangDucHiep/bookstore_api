namespace BookStore.Infrastructure.Email;

public class EmailOptions
{
    public const string SectionName = "Email";
    public const string SmtpProvider = "Smtp";
    public const string ResendProvider = "Resend";

    /// <summary>Chọn cài đặt IEmailSender: "Smtp" hoặc "Resend".</summary>
    public string Provider { get; set; } = SmtpProvider;

    public string From { get; set; } = "noreply@bookstore.local";
    public double PollIntervalSeconds { get; set; } = 5;
    public int BatchSize { get; set; } = 20;
}
