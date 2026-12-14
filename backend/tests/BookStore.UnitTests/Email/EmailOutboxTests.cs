using BookStore.Domain.Common;
using BookStore.Domain.Email;
using FluentAssertions;

namespace BookStore.UnitTests.Email;

public class EmailOutboxTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    private static EmailOutbox NewEmail() => EmailOutbox.Create("a@b.com", "Subject", "<p>hi</p>", "generic", Now);

    [Fact]
    public void Create_StartsPendingAndDueImmediately()
    {
        var email = NewEmail();

        email.Status.Should().Be(EmailStatus.Pending);
        email.RetryCount.Should().Be(0);
        email.ScheduledAt.Should().Be(Now);
    }

    [Fact]
    public void MarkSent_SetsStatusAndSentAt()
    {
        var email = NewEmail();

        email.MarkSent(Now.AddSeconds(3));

        email.Status.Should().Be(EmailStatus.Sent);
        email.SentAt.Should().Be(Now.AddSeconds(3));
    }

    [Fact]
    public void MarkSent_ClearsBodyBecauseItHoldsTokens()
    {
        var email = NewEmail();

        email.MarkSent(Now.AddSeconds(3));

        email.Body.Should().BeEmpty();
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(3, 8)]
    [InlineData(4, 16)]
    public void RegisterFailure_BelowLimit_StaysPendingWithExponentialBackoff(int failures, int expectedMinutes)
    {
        var email = NewEmail();

        for (var i = 0; i < failures; i++)
            email.RegisterFailure("smtp down", Now);

        email.Status.Should().Be(EmailStatus.Pending);
        email.RetryCount.Should().Be(failures);
        email.LastError.Should().Be("smtp down");
        email.ScheduledAt.Should().Be(Now.AddMinutes(expectedMinutes));
    }

    [Fact]
    public void RegisterFailure_FifthFailure_MarksFailed()
    {
        var email = NewEmail();

        for (var i = 0; i < EmailOutbox.MaxRetries; i++)
            email.RegisterFailure("smtp down", Now);

        email.Status.Should().Be(EmailStatus.Failed);
        email.RetryCount.Should().Be(5);
    }

    [Fact]
    public void RegisterFailure_LongError_IsTruncated()
    {
        var email = NewEmail();

        email.RegisterFailure(new string('x', 5000), Now);

        email.LastError!.Length.Should().BeLessThanOrEqualTo(EmailOutbox.MaxErrorLength);
    }

    [Fact]
    public void MarkSent_WhenNotPending_Throws()
    {
        var email = NewEmail();
        email.MarkSent(Now);

        var act = () => email.MarkSent(Now);

        act.Should().Throw<DomainException>();
    }
}
