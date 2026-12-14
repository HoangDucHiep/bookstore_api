using BookStore.Domain.Users;

namespace BookStore.Application.Users;

/// <summary>Thông tin user cho Admin; không bao giờ có PasswordHash hay token.</summary>
public record AdminUserResponse(
    Guid Id,
    string Email,
    string FullName,
    string? Phone,
    UserRole Role,
    bool EmailConfirmed,
    bool IsActive,
    DateTime CreatedAt);
