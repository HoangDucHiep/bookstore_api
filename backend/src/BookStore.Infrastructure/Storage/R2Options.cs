namespace BookStore.Infrastructure.Storage;

/// <summary>Cấu hình kết nối và URL công khai cho Cloudflare R2.</summary>
public class R2Options
{
    public const string SectionName = "R2";

    public string AccountId { get; set; } = "";
    public string AccessKeyId { get; set; } = "";
    public string SecretAccessKey { get; set; } = "";
    public string BucketName { get; set; } = "";
    public string PublicBaseUrl { get; set; } = "";

    public override string ToString() =>
        $"R2Options {{ AccountId = {AccountId}, BucketName = {BucketName}, PublicBaseUrl = {PublicBaseUrl}, AccessKeyId = [REDACTED], SecretAccessKey = [REDACTED] }}";
}
