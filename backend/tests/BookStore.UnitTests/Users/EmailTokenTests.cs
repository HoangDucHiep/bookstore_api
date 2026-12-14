using BookStore.Domain.Common;
using BookStore.Domain.Users;
using FluentAssertions;

namespace BookStore.UnitTests.Users;

public class EmailTokenTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    private static EmailToken NewToken() =>
        EmailToken.Create(Guid.NewGuid(), EmailTokenType.ConfirmEmail, "hash", Now, TimeSpan.FromHours(24));

    [Fact]
    public void IsUsable_BeforeExpiry_True() => NewToken().IsUsable(Now.AddHours(23)).Should().BeTrue();

    [Fact]
    public void IsUsable_AtExpiry_False() => NewToken().IsUsable(Now.AddHours(24)).Should().BeFalse();

    [Fact]
    public void MarkUsed_Twice_Throws()
    {
        var token = NewToken();
        token.MarkUsed(Now);

        var act = () => token.MarkUsed(Now.AddMinutes(1));

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void MarkUsed_AfterExpiry_Throws() =>
        FluentActions.Invoking(() => NewToken().MarkUsed(Now.AddHours(25))).Should().Throw<DomainException>();

    [Fact]
    public void Revoke_UnusedToken_MakesItUnusable()
    {
        var token = NewToken();
        token.Revoke(Now);
        token.IsUsable(Now).Should().BeFalse();
    }
}
