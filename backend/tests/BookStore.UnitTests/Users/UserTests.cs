using BookStore.Domain.Common;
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

    [Fact]
    public void UpdateProfile_ChangesNameAndPhoneButNotEmailOrRole()
    {
        var user = User.Register("an@example.com", "hash", "An", DateTime.UtcNow);

        user.UpdateProfile("  Nguyễn An ", " 0901234567 ");

        user.FullName.Should().Be("Nguyễn An");
        user.Phone.Should().Be("0901234567");
        user.Email.Should().Be("an@example.com");
        user.Role.Should().Be(UserRole.Customer);
    }

    [Fact]
    public void UpdateProfile_BlankPhone_ClearsPhone()
    {
        var user = User.Register("an@example.com", "hash", "An", DateTime.UtcNow);
        user.UpdateProfile("An", "0901234567");

        user.UpdateProfile("An", "  ");

        user.Phone.Should().BeNull();
    }

    [Fact]
    public void UpdateProfile_BlankName_Throws()
    {
        var user = User.Register("an@example.com", "hash", "An", DateTime.UtcNow);

        var act = () => user.UpdateProfile(" ", null);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void UpdateAvatar_ValidUrl_SetsAvatarUrl()
    {
        var user = User.Register("an@example.com", "hash", "An", DateTime.UtcNow);

        user.UpdateAvatar("  /uploads/avatars/abc.webp  ");

        user.AvatarUrl.Should().Be("/uploads/avatars/abc.webp");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void UpdateAvatar_BlankUrl_Throws(string blank)
    {
        var user = User.Register("an@example.com", "hash", "An", DateTime.UtcNow);

        var act = () => user.UpdateAvatar(blank);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void RemoveAvatar_ClearsAvatarUrl()
    {
        var user = User.Register("an@example.com", "hash", "An", DateTime.UtcNow);
        user.UpdateAvatar("https://cdn.example.com/avatars/abc.webp");

        user.RemoveAvatar();

        user.AvatarUrl.Should().BeNull();
    }

    [Fact]
    public void Lock_Customer_DeactivatesAndBlocksSignIn()
    {
        var user = User.Register("an@example.com", "hash", "An", DateTime.UtcNow);
        user.ConfirmEmail();

        user.Lock();

        user.IsActive.Should().BeFalse();
        user.CanSignIn.Should().BeFalse();
    }

    [Fact]
    public void Lock_Admin_Throws_AndStaysActive()
    {
        var admin = User.CreateAdmin("admin@example.com", "hash", "Admin", DateTime.UtcNow);

        var act = admin.Lock;

        act.Should().Throw<DomainException>();
        admin.IsActive.Should().BeTrue();
    }

    [Fact]
    public void Unlock_LockedCustomer_ReactivatesAndIsIdempotent()
    {
        var user = User.Register("an@example.com", "hash", "An", DateTime.UtcNow);
        user.ConfirmEmail();
        user.Lock();
        user.Lock();

        user.Unlock();
        user.Unlock();

        user.IsActive.Should().BeTrue();
        user.CanSignIn.Should().BeTrue();
    }
}
