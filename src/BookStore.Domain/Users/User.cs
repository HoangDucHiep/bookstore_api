using BookStore.Domain.Common;

namespace BookStore.Domain.Users;

public class User
{
    private User() { }

    public Guid Id { get; private set; }
    public string Email { get; private set; } = "";
    public string PasswordHash { get; private set; } = "";
    public string FullName { get; private set; } = "";
    public string? Phone { get; private set; }
    public string? AvatarUrl { get; private set; }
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

    /// <summary>Tạo tài khoản Admin đã xác nhận email (dùng cho seed). Email phải đã được chuẩn hóa.</summary>
    public static User CreateAdmin(string email, string passwordHash, string fullName, DateTime now) => new()
    {
        Id = Guid.NewGuid(),
        Email = email,
        PasswordHash = passwordHash,
        FullName = fullName,
        Role = UserRole.Admin,
        EmailConfirmed = true,
        IsActive = true,
        CreatedAt = now,
    };

    /// <summary>Được phép đăng nhập khi đã xác nhận email và chưa bị khóa.</summary>
    public bool CanSignIn => EmailConfirmed && IsActive;

    public void ConfirmEmail()
    {
        if (!IsActive)
            throw new DomainException("Tài khoản đã bị khóa, không thể xác nhận email.");
        EmailConfirmed = true;
    }

    public void ChangePassword(string newPasswordHash)
    {
        if (!IsActive)
            throw new DomainException("Tài khoản đã bị khóa, không thể đổi mật khẩu.");
        PasswordHash = newPasswordHash;
    }

    /// <summary>Cập nhật hồ sơ; email và role không đổi được ở đây. Phone rỗng nghĩa là xóa số điện thoại.</summary>
    public void UpdateProfile(string fullName, string? phone)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainException("Họ tên không được để trống.");
        FullName = fullName.Trim();
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
    }

    public void UpdateAvatar(string avatarUrl)
    {
        if (string.IsNullOrWhiteSpace(avatarUrl))
            throw new DomainException("Đường dẫn ảnh đại diện không được để trống.");
        AvatarUrl = avatarUrl.Trim();
    }

    public void RemoveAvatar() => AvatarUrl = null;

    /// <summary>
    /// Admin khóa tài khoản: không đăng nhập, refresh, đổi mật khẩu được nữa. Không khóa được Admin
    /// (kể cả tự khóa mình) để hệ thống không bao giờ mất hết người quản trị. Gọi lại khi đã khóa thì không đổi gì.
    /// </summary>
    public void Lock()
    {
        if (Role == UserRole.Admin)
            throw new DomainException("Không thể khóa tài khoản Admin.");
        IsActive = false;
    }

    /// <summary>Admin mở khóa tài khoản; gọi lại khi đang hoạt động thì không đổi gì.</summary>
    public void Unlock() => IsActive = true;
}
