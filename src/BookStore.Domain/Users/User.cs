using BookStore.Domain.Common;

namespace BookStore.Domain.Users;

public class User
{
    private User() { }

    public Guid Id { get; private set; }
    public string Email { get; private set; } = "";
    public string PasswordHash { get; private set; } = "";
    public string FullName { get; private set; } = "";
    public UserRole Role { get; private set; }
    public bool EmailConfirmed { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }

    /// <summary>Tạo tài khoản Customer mới, chưa xác nhận email. Email phải đã được chuẩn hóa.</summary>
    public static User Register(string email, string passwordHash, string fullName, DateTime now) => new()
    {
        Id = Guid.NewGuid(),
        Email = email,
        PasswordHash = passwordHash,
        FullName = fullName,
        Role = UserRole.Customer,
        EmailConfirmed = false,
        IsActive = true,
        CreatedAt = now,
    };

    public void ConfirmEmail()
    {
        if (!IsActive)
            throw new DomainException("Tài khoản đã bị khóa, không thể xác nhận email.");
        EmailConfirmed = true;
    }
}
