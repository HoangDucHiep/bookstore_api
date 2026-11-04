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

    [Fact]
    public void CreateAdmin_CreatesConfirmedActiveAdmin()
    {
        var user = User.CreateAdmin("admin@example.com", "hash", "Administrator", DateTime.UtcNow);

        user.Role.Should().Be(UserRole.Admin);
        user.CanSignIn.Should().BeTrue();
    }

    [Fact]
    public void CanSignIn_UnconfirmedUser_False() =>
        User.Register("an@example.com", "hash", "An", DateTime.UtcNow).CanSignIn.Should().BeFalse();

    [Fact]
    public void ChangePassword_ActiveUser_UpdatesPasswordHash()
    {
        var user = User.Register("an@example.com", "old-hash", "An", DateTime.UtcNow);

        user.ChangePassword("new-hash");

        user.PasswordHash.Should().Be("new-hash");
    }
}
