namespace BookStore.Infrastructure.Email;

/// <summary>Cấu hình gọi Resend HTTP API.</summary>
public class ResendOptions
{
    public const string SectionName = "Resend";

    public string ApiKey { get; set; } = "";
    public string BaseUrl { get; set; } = "https://api.resend.com";
    public int TimeoutSeconds { get; set; } = 10;

    public override string ToString() =>
        $"ResendOptions {{ BaseUrl = {BaseUrl}, TimeoutSeconds = {TimeoutSeconds}, ApiKey = [REDACTED] }}";
}
