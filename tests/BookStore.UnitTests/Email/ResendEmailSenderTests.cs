using System.Net;
using System.Text.Json;
using BookStore.Infrastructure.Email;
using FluentAssertions;
using Microsoft.Extensions.Options;

namespace BookStore.UnitTests.Email;

public class ResendEmailSenderTests
{
    private const string ApiKey = "re_test_super_secret_key_123";

    private static (ResendEmailSender Sender, CapturingLogger<ResendEmailSender> Logger) Create(
        FakeHttpMessageHandler handler, int timeoutSeconds = 10)
    {
        var http = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://resend.test/"),
            Timeout = TimeSpan.FromSeconds(timeoutSeconds),
        };
        var logger = new CapturingLogger<ResendEmailSender>();
        var sender = new ResendEmailSender(
            http,
            Options.Create(new EmailOptions { From = "BookStore <noreply@example.com>" }),
            Options.Create(new ResendOptions { ApiKey = ApiKey }),
            logger);
        return (sender, logger);
    }

    private static FakeHttpMessageHandler Responding(HttpStatusCode status, string body = "") =>
        new((_, _) => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) }));

    private static FakeHttpMessageHandler Hanging() =>
        new(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

    [Fact]
    public async Task SendAsync_OnSuccess_PostsExpectedRequest()
    {
        var handler = Responding(HttpStatusCode.OK, "{\"id\":\"abc\"}");
        var (sender, _) = Create(handler);

        await sender.SendAsync("user@example.com", "Chào", "<p>Hi</p>", CancellationToken.None);

        handler.Request!.Method.Should().Be(HttpMethod.Post);
        handler.Request.RequestUri!.ToString().Should().Be("https://resend.test/emails");
        handler.Request.Headers.Authorization!.Scheme.Should().Be("Bearer");
        handler.Request.Headers.Authorization.Parameter.Should().Be(ApiKey);
        using var json = JsonDocument.Parse(handler.RequestBody!);
        var root = json.RootElement;
        root.GetProperty("from").GetString().Should().Be("BookStore <noreply@example.com>");
        root.GetProperty("to")[0].GetString().Should().Be("user@example.com");
        root.GetProperty("subject").GetString().Should().Be("Chào");
        root.GetProperty("html").GetString().Should().Be("<p>Hi</p>");
    }

    [Theory]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task SendAsync_OnErrorStatus_ThrowsWithStatusAndWithoutKey(HttpStatusCode status)
    {
        var handler = Responding(status, "{\"message\":\"bad request, key " + ApiKey + " echoed\"}");
        var (sender, logger) = Create(handler);

        var act = () => sender.SendAsync("u@example.com", "s", "<p/>", CancellationToken.None);

        var ex = (await act.Should().ThrowAsync<HttpRequestException>()).Which;
        ex.Message.Should().Contain(((int)status).ToString()).And.Contain("bad request");
        ex.ToString().Should().NotContain(ApiKey).And.NotContain("Bearer");
        logger.Messages.Should().NotBeEmpty();
        logger.Messages.Should().AllSatisfy(m => m.Should().NotContain(ApiKey));
    }

    [Fact]
    public async Task SendAsync_WithLongErrorBody_TruncatesAndStripsControlChars()
    {
        var handler = Responding(HttpStatusCode.BadRequest, "line1\r\nline2 " + new string('x', 5000));
        var (sender, _) = Create(handler);

        var act = () => sender.SendAsync("u@example.com", "s", "<p/>", CancellationToken.None);

        var message = (await act.Should().ThrowAsync<HttpRequestException>()).Which.Message;
        message.Length.Should().BeLessThan(300);
        message.Should().NotContain("\r").And.NotContain("\n").And.EndWith("...");
    }

    [Fact]
    public async Task SendAsync_WhenHttpClientTimesOut_ThrowsTimeoutNotCancellation()
    {
        var (sender, _) = Create(Hanging(), timeoutSeconds: 1);

        var act = () => sender.SendAsync("u@example.com", "s", "<p/>", CancellationToken.None);

        await act.Should().ThrowAsync<TimeoutException>();
    }

    [Fact]
    public async Task SendAsync_WhenCallerCancels_ThrowsOperationCanceled()
    {
        var (sender, _) = Create(Hanging());
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        var act = () => sender.SendAsync("u@example.com", "s", "<p/>", cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public void ResendOptions_ToString_RedactsApiKey()
    {
        new ResendOptions { ApiKey = ApiKey }.ToString().Should().NotContain(ApiKey).And.Contain("[REDACTED]");
    }
}
