using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Email;
using BookStore.Infrastructure.Email;
using BookStore.Infrastructure.Persistence;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace BookStore.IntegrationTests.Email;

[Collection(PostgresCollection.Name)]
public class EmailOutboxProcessorTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly DateTime Start = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    private readonly IEmailSender _sender = Substitute.For<IEmailSender>();
    private readonly FakeClock _clock = new(Start);
    private AppDbContext _db = null!;

    public async Task InitializeAsync()
    {
        // Mỗi test một database riêng để các test không nhặt email của nhau.
        _db = await TestDatabase.CreateAsync(postgres.ConnectionString);
    }

    public async Task DisposeAsync()
    {
        await _db.Database.EnsureDeletedAsync();
        await _db.DisposeAsync();
    }

    private EmailOutboxProcessor NewProcessor() =>
        new(_db, _sender, _clock, Options.Create(new EmailOptions()), NullLogger<EmailOutboxProcessor>.Instance);

    private void SenderAlwaysFails() =>
        _sender.SendAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("smtp down")));

    private async Task<EmailOutbox> AddPendingAsync(string to = "a@b.com", DateTime? scheduledAt = null)
    {
        var email = EmailOutbox.Create(to, "Hi", "<p>hi</p>", "generic", scheduledAt ?? Start);
        _db.EmailOutbox.Add(email);
        await _db.SaveChangesAsync();
        return email;
    }

    private async Task<EmailOutbox> ReloadAsync(Guid id)
    {
        _db.ChangeTracker.Clear();
        return await _db.EmailOutbox.SingleAsync(e => e.Id == id);
    }

    [Fact]
    public async Task ProcessPending_SendSucceeds_MarksSent()
    {
        var email = await AddPendingAsync();

        await NewProcessor().ProcessPendingAsync(CancellationToken.None);

        await _sender.Received(1).SendAsync("a@b.com", "Hi", "<p>hi</p>", Arg.Any<CancellationToken>());
        var saved = await ReloadAsync(email.Id);
        saved.Status.Should().Be(EmailStatus.Sent);
        saved.SentAt.Should().Be(Start);
    }

    [Fact]
    public async Task ProcessPending_SendFails_SchedulesRetryWithBackoff()
    {
        var email = await AddPendingAsync();
        SenderAlwaysFails();

        await NewProcessor().ProcessPendingAsync(CancellationToken.None);

        var saved = await ReloadAsync(email.Id);
        saved.Status.Should().Be(EmailStatus.Pending);
        saved.RetryCount.Should().Be(1);
        saved.LastError.Should().Contain("smtp down");
        saved.ScheduledAt.Should().Be(Start.AddMinutes(2));
    }

    [Fact]
    public async Task ProcessPending_BeforeScheduledTime_DoesNotRetryYet()
    {
        var email = await AddPendingAsync();
        SenderAlwaysFails();
        await NewProcessor().ProcessPendingAsync(CancellationToken.None);
        _sender.ClearReceivedCalls();

        _clock.UtcNow = Start.AddMinutes(1);
        await NewProcessor().ProcessPendingAsync(CancellationToken.None);

        await _sender.DidNotReceiveWithAnyArgs().SendAsync(default!, default!, default!, default);
        (await ReloadAsync(email.Id)).RetryCount.Should().Be(1);
    }

    [Fact]
    public async Task ProcessPending_FailsFiveTimes_BecomesFailedAndStopsRetrying()
    {
        var email = await AddPendingAsync();
        SenderAlwaysFails();

        for (var i = 0; i < EmailOutbox.MaxRetries + 2; i++)
        {
            _clock.UtcNow = _clock.UtcNow.AddHours(1); // luôn vượt qua thời điểm hẹn lại
            await NewProcessor().ProcessPendingAsync(CancellationToken.None);
        }

        var saved = await ReloadAsync(email.Id);
        saved.Status.Should().Be(EmailStatus.Failed);
        saved.RetryCount.Should().Be(5);
        await _sender.ReceivedWithAnyArgs(5).SendAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task ProcessPending_OneEmailFails_OthersStillSent()
    {
        var bad = await AddPendingAsync("bad@b.com");
        var good = await AddPendingAsync("good@b.com", Start.AddSeconds(1));
        _sender.SendAsync(default!, default!, default!, default).ReturnsForAnyArgs(ci =>
            ci.ArgAt<string>(0) == "bad@b.com"
                ? Task.FromException(new InvalidOperationException("boom"))
                : Task.CompletedTask);
        _clock.UtcNow = Start.AddMinutes(1);

        await NewProcessor().ProcessPendingAsync(CancellationToken.None);

        (await ReloadAsync(bad.Id)).RetryCount.Should().Be(1);
        (await ReloadAsync(good.Id)).Status.Should().Be(EmailStatus.Sent);
    }
}
