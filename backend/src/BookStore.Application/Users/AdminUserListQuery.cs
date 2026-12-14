using BookStore.Domain.Users;

namespace BookStore.Application.Users;

/// <summary>Tham số lọc, tìm theo email hoặc họ tên và phân trang danh sách user cho Admin.</summary>
public record AdminUserListQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    UserRole? Role = null,
    bool? IsActive = null);
