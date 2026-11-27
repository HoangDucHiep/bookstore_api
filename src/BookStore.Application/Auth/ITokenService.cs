using BookStore.Domain.Users;

namespace BookStore.Application.Auth;

public interface ITokenService
{
    /// <summary>Phát hành JWT access token cho user (chứa sub, email, role).</summary>
    AccessToken CreateAccessToken(User user);
}
