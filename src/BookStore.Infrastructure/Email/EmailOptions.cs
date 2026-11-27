namespace BookStore.Infrastructure.Email;

public class EmailOptions
{
    public const string SectionName = "Email";

    public string From { get; set; } = "noreply@bookstore.local";
    public double PollIntervalSeconds { get; set; } = 5;
    public int BatchSize { get; set; } = 20;
}

public class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1025;
}
