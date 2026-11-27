namespace BookStore.Infrastructure.Email;

public class EmailOptions
{
    public const string SectionName = "Email";

    public string From { get; set; } = "noreply@bookstore.local";
    public double PollIntervalSeconds { get; set; } = 5;
    public int BatchSize { get; set; } = 20;
}
