using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using BookStore.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStore.Infrastructure.Email;

/// <summary>
/// Gửi email qua Resend HTTP API (POST /emails). Không retry ở đây: lỗi được ném lên để outbox retry theo backoff.
/// </summary>
public class ResendEmailSender(
    HttpClient http,
    IOptions<EmailOptions> email,
    IOptions<ResendOptions> resend,
    ILogger<ResendEmailSender> logger) : IEmailSender
{
    private const int MaxBodyChars = 200;

    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken)
    {
        var apiKey = resend.Value.ApiKey;
        using var request = new HttpRequestMessage(HttpMethod.Post, "emails")
        {
            Content = JsonContent.Create(new { from = email.Value.From, to = new[] { to }, subject, html = htmlBody }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
                return;

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var status = (int)response.StatusCode;
            logger.LogWarning("Resend trả về HTTP {StatusCode}", status);
            throw new HttpRequestException(
                $"Resend trả về HTTP {status}: {Sanitize(body, apiKey)}", null, response.StatusCode);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Hết timeout của HttpClient. Đổi kiểu để outbox coi là lỗi gửi (retry) thay vì app đang tắt.
            logger.LogWarning("Resend quá thời gian chờ");
            throw new TimeoutException("Gọi Resend quá thời gian chờ.");
        }
    }

    // Bỏ ký tự điều khiển, che key nếu API lỡ echo lại, rồi cắt ngắn để LastError không phình to.
    private static string Sanitize(string body, string apiKey)
    {
        if (apiKey.Length > 0)
            body = body.Replace(apiKey, "[REDACTED]", StringComparison.Ordinal);

        var sb = new StringBuilder();
        foreach (var c in body)
        {
            if (sb.Length >= MaxBodyChars)
            {
                sb.Append("...");
                break;
            }
            sb.Append(char.IsControl(c) ? ' ' : c);
        }
        return sb.ToString();
    }
}
