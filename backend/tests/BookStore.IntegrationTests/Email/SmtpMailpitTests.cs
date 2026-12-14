using System.Text.Json;
using BookStore.Domain.Email;
using BookStore.Infrastructure.Email;
using BookStore.IntegrationTests.Infrastructure;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace BookStore.IntegrationTests.Email;

[Collection(PostgresCollection.Name)]
public class SmtpMailpitTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly IContainer _mailpit = new ContainerBuilder("axllent/mailpit:latest")
        .WithPortBinding(1025, true)
        .WithPortBinding(8025, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(8025).ForPath("/api/v1/info")))
        .Build();

    public Task InitializeAsync() => _mailpit.StartAsync();

    public Task DisposeAsync() => _mailpit.DisposeAsync().AsTask();

    [Fact]
    public async Task EnqueuedEmail_IsDeliveredToMailpit_AndMarkedSent()
    {
        await using var db = await TestDatabase.CreateAsync(postgres.ConnectionString);
        var clock = new FakeClock(DateTime.UtcNow);
        var emailOptions = Options.Create(new EmailOptions { From = "noreply@bookstore.local" });
        var smtpOptions = Options.Create(new SmtpOptions { Host = _mailpit.Hostname, Port = _mailpit.GetMappedPublicPort(1025) });

        var outbox = new EmailOutboxService(db, new EmailTemplateRenderer(), clock);
        outbox.Enqueue("reader@example.com", "Chào bạn", "generic",
            new Dictionary<string, string> { ["Title"] = "Xin chào <b>An</b>", ["Message"] = "Cảm ơn bạn đã đăng ký." });
        await db.SaveChangesAsync();

        var processor = new EmailOutboxProcessor(
            db, new SmtpEmailSender(emailOptions, smtpOptions), clock, emailOptions, NullLogger<EmailOutboxProcessor>.Instance);
        await processor.ProcessPendingAsync(CancellationToken.None);

        using var http = new HttpClient { BaseAddress = new Uri($"http://{_mailpit.Hostname}:{_mailpit.GetMappedPublicPort(8025)}") };
        using var messages = JsonDocument.Parse(await http.GetStringAsync("/api/v1/messages"));
        var message = messages.RootElement.GetProperty("messages").EnumerateArray().Should().ContainSingle().Subject;
        message.GetProperty("Subject").GetString().Should().Be("Chào bạn");
        message.GetProperty("To")[0].GetProperty("Address").GetString().Should().Be("reader@example.com");
        message.GetProperty("From").GetProperty("Address").GetString().Should().Be("noreply@bookstore.local");

        var id = message.GetProperty("ID").GetString();
        using var detail = JsonDocument.Parse(await http.GetStringAsync($"/api/v1/message/{id}"));
        detail.RootElement.GetProperty("HTML").GetString().Should().Contain("&lt;b&gt;An&lt;/b&gt;");

        (await db.EmailOutbox.SingleAsync()).Status.Should().Be(EmailStatus.Sent);
    }
}
