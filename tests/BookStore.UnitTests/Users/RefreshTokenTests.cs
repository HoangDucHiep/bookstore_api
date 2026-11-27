using BookStore.Domain.Common;
using BookStore.Domain.Users;
using FluentAssertions;

namespace BookStore.UnitTests.Users;

public class RefreshTokenTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    private static RefreshToken NewToken() =>
        RefreshToken.Create(Guid.NewGuid(), "hash", Now, TimeSpan.FromDays(7));

    [Fact]
    public void IsActive_BeforeExpiry_True() => NewToken().IsActive(Now.AddDays(6)).Should().BeTrue();

    [Fact]
    public void IsActive_AtExpiry_False() => NewToken().IsActive(Now.AddDays(7)).Should().BeFalse();

    [Fact]
    public void Rotate_ActiveToken_RevokesAndLinksReplacement()
    {
        var token = NewToken();

        token.Rotate("new-hash", Now.AddMinutes(1));

        token.IsActive(Now.AddMinutes(1)).Should().BeFalse();
        token.WasReplaced.Should().BeTrue();
        token.ReplacedByTokenHash.Should().Be("new-hash");
    }

    [Fact]
    public void Rotate_Twice_Throws()
    {
        var token = NewToken();
        token.Rotate("a", Now);

        var act = () => token.Rotate("b", Now);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Revoke_DoesNotMarkAsReplaced()
    {
        var token = NewToken();

        token.Revoke(Now);

        token.IsActive(Now).Should().BeFalse();
        token.WasReplaced.Should().BeFalse();
    }
}
