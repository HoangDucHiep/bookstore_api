using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using BookStore.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStore.Infrastructure.Storage;

/// <summary>Lưu và xóa file trên Cloudflare R2 qua API tương thích S3.</summary>
public class R2FileStorage : IFileStorage
{
    private readonly IAmazonS3 _s3;
    private readonly ILogger<R2FileStorage> _logger;
    private readonly string _bucketName;
    private readonly string _normalizedBaseUrl;
    private readonly Uri _publicBaseUri;
    private readonly string _basePathPrefix;

    public R2FileStorage(IAmazonS3 s3, IOptions<R2Options> options, ILogger<R2FileStorage> logger)
    {
        _s3 = s3;
        _logger = logger;

        var value = options.Value;
        _bucketName = value.BucketName;
        _normalizedBaseUrl = value.PublicBaseUrl.Trim().TrimEnd('/');
        _publicBaseUri = new Uri(_normalizedBaseUrl, UriKind.Absolute);
        _basePathPrefix = _publicBaseUri.AbsolutePath.TrimEnd('/') + "/";
    }

    public static AmazonS3Config CreateClientConfig(R2Options options) => new()
    {
        ServiceURL = $"https://{options.AccountId.Trim()}.r2.cloudflarestorage.com",
        AuthenticationRegion = "auto",
        ForcePathStyle = true,
        // R2 chưa hỗ trợ đầy đủ flexible checksum mặc định của AWSSDK.S3 v4.
        RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
        ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
    };

    public async Task<string> SaveAsync(string path, Stream content, string contentType, CancellationToken cancellationToken)
    {
        var key = NormalizeKey(path);
        var request = new PutObjectRequest
        {
            BucketName = _bucketName,
            Key = key,
            InputStream = content,
            ContentType = contentType,
            AutoCloseStream = false,
            // R2 không hỗ trợ streaming SigV4 payload signing và checksum trailer mặc định.
            DisablePayloadSigning = true,
            DisableDefaultChecksumValidation = true,
        };

        await _s3.PutObjectAsync(request, cancellationToken);
        return $"{_normalizedBaseUrl}/{key}";
    }

    public async Task DeleteAsync(string url, CancellationToken cancellationToken)
    {
        if (!TryExtractKey(url, out var key))
        {
            _logger.LogWarning("Bỏ qua xóa file trên R2 vì URL không hợp lệ hoặc không thuộc PublicBaseUrl: {Url}", url);
            return;
        }

        try
        {
            await _s3.DeleteObjectAsync(new DeleteObjectRequest
            {
                BucketName = _bucketName,
                Key = key,
            }, cancellationToken);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            // Object đã không còn trên bucket thì coi như đã xóa.
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Không xóa được object {Key} trên R2 bucket {BucketName}.", key, _bucketName);
        }
    }

    private static string NormalizeKey(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Đường dẫn file không hợp lệ.", nameof(path));

        var normalized = path.Replace('\\', '/').TrimStart('/');
        if (!IsValidRelativeKey(normalized))
            throw new ArgumentException("Đường dẫn file không hợp lệ.", nameof(path));

        return normalized;
    }

    private bool TryExtractKey(string url, out string key)
    {
        key = "";
        if (string.IsNullOrWhiteSpace(url)
            || url.Contains('\\')
            || url.Contains("/../", StringComparison.Ordinal)
            || url.Contains("/./", StringComparison.Ordinal)
            || url.EndsWith("/..", StringComparison.Ordinal)
            || url.EndsWith("/.", StringComparison.Ordinal))
            return false;

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return false;

        if (Uri.Compare(uri, _publicBaseUri, UriComponents.SchemeAndServer, UriFormat.SafeUnescaped, StringComparison.OrdinalIgnoreCase) != 0)
            return false;

        if (!string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            return false;

        if (!uri.AbsolutePath.StartsWith(_basePathPrefix, StringComparison.Ordinal))
            return false;

        var candidate = Uri.UnescapeDataString(uri.AbsolutePath[_basePathPrefix.Length..]);
        if (!IsValidRelativeKey(candidate))
            return false;

        key = candidate;
        return true;
    }

    private static bool IsValidRelativeKey(string candidate)
    {
        if (string.IsNullOrEmpty(candidate))
            return false;

        var segments = candidate.Split('/');
        return !segments.Any(s => s is "" or "." or "..");
    }
}
