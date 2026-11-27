using BookStore.Domain.Users;
using FluentAssertions;

namespace BookStore.UnitTests.Users;

public class UserTests
{
    [Fact]
    public void Register_CreatesUnconfirmedActiveCustomer()
    {
        var user = User.Register("an@example.com", "hash", "An", DateTime.UtcNow);

        user.EmailConfirmed.Should().BeFalse();
        user.IsActive.Should().BeTrue();
        user.Role.Should().Be(UserRole.Customer);
    }

    [Fact]
    public void ConfirmEmail_SetsEmailConfirmed()
    {
        var user = User.Register("an@example.com", "hash", "An", DateTime.UtcNow);
        user.ConfirmEmail();
        user.EmailConfirmed.Should().BeTrue();
    }
}
