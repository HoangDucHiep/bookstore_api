using BookStore.Application.Common.Models;

namespace BookStore.Application.Users;

public interface IAdminUserService
{
    /// <summary>Danh sách user (mới nhất trước), lọc theo role, trạng thái khóa và tìm theo email hoặc họ tên.</summary>
    Task<PagedResult<AdminUserResponse>> ListAsync(AdminUserListQuery query, CancellationToken cancellationToken);

    /// <summary>Khóa hoặc mở khóa user (ADMIN-1); khóa thì thu hồi mọi refresh token. Khóa Admin là DomainException (422).</summary>
    Task<AdminUserResponse> SetActiveAsync(Guid userId, SetUserActiveRequest request, CancellationToken cancellationToken);
}
