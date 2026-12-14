using Microsoft.Extensions.Options;

namespace BookStore.Infrastructure.Storage;

/// <summary>Chặn app khởi động khi chọn Storage:Provider=R2 nhưng thiếu hoặc sai cấu hình R2.</summary>
public class R2OptionsValidator : IValidateOptions<R2Options>
{
    public ValidateOptionsResult Validate(string? name, R2Options options)
    {
        var errors = new List<string>();

        if (!IsValidAccountId(options.AccountId))
            errors.Add("Thiếu hoặc sai định dạng R2:AccountId (R2__AccountId).");
        if (string.IsNullOrWhiteSpace(options.AccessKeyId))
            errors.Add("Thiếu R2:AccessKeyId (R2__AccessKeyId).");
        if (string.IsNullOrWhiteSpace(options.SecretAccessKey))
            errors.Add("Thiếu R2:SecretAccessKey (R2__SecretAccessKey).");
        if (string.IsNullOrWhiteSpace(options.BucketName))
            errors.Add("Thiếu R2:BucketName (R2__BucketName).");
        if (!IsValidHttpUrl(options.PublicBaseUrl))
            errors.Add("Thiếu hoặc sai định dạng R2:PublicBaseUrl (R2__PublicBaseUrl, phải là URL http/https tuyệt đối).");

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }

    private static bool IsValidAccountId(string accountId)
    {
        if (string.IsNullOrWhiteSpace(accountId))
            return false;

        var trimmed = accountId.Trim();
        var expectedHost = $"{trimmed}.r2.cloudflarestorage.com";
        return Uri.TryCreate($"https://{expectedHost}", UriKind.Absolute, out var uri)
            && uri.Host.Equals(expectedHost, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsValidHttpUrl(string url) =>
        !string.IsNullOrWhiteSpace(url)
        && Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
