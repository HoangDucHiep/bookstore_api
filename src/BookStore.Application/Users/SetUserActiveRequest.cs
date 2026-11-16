namespace BookStore.Application.Users;

/// <summary>Khóa (isActive = false) hoặc mở khóa (isActive = true) tài khoản.</summary>
public record SetUserActiveRequest(bool? IsActive);
