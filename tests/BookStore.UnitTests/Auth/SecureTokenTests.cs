using BookStore.Application.Common.Security;
using FluentAssertions;

namespace BookStore.UnitTests.Auth;

public class SecureTokenTests
{
    [Fact]
    public void Generate_ReturnsDistinctUrlSafeTokens()
    {
        var a = SecureToken.Generate();
        var b = SecureToken.Generate();

        a.Should().NotBe(b);
        a.Should().MatchRegex("^[A-Za-z0-9_-]{43}$");
    }

    [Fact]
    public void Hash_IsDeterministicAndDoesNotContainToken()
    {
        var token = SecureToken.Generate();

        SecureToken.Hash(token).Should().Be(SecureToken.Hash(token)).And.HaveLength(64).And.NotContain(token);
        SecureToken.Hash(token).Should().NotBe(SecureToken.Hash(SecureToken.Generate()));
    }
}
