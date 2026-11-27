using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace BookStore.Infrastructure.Auth;

/// <summary>Bọc PasswordHasher của ASP.NET Core (PBKDF2, salt ngẫu nhiên, có versioning).</summary>
public class IdentityPasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<User> _hasher = new();

    public IdentityPasswordHasher() => DummyHash = Hash(Guid.NewGuid().ToString());

    public string DummyHash { get; }

    public string Hash(string password) => _hasher.HashPassword(null!, password);

    public bool Verify(string hash, string password) =>
        _hasher.VerifyHashedPassword(null!, hash, password) != PasswordVerificationResult.Failed;
}
