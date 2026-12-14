using BookStore.Application.Common.Models;
using BookStore.Application.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Users;

/// <summary>Admin quản lý tài khoản user (ADMIN-1).</summary>
[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/admin/users")]
public class AdminUsersController(IAdminUserService adminUserService) : ControllerBase
{
    /// <summary>Danh sách user (phân trang, mới nhất trước), lọc theo role, isActive và tìm theo email hoặc họ tên.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<AdminUserResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListAsync([FromQuery] AdminUserListQuery query, CancellationToken cancellationToken) =>
        Ok(await adminUserService.ListAsync(query, cancellationToken));

    /// <summary>
    /// Khóa (isActive = false) hoặc mở khóa (isActive = true) user. Khóa thì thu hồi mọi refresh token;
    /// access token đã phát còn hiệu lực tới khi hết hạn (tối đa 15 phút). Khóa tài khoản Admin trả 422.
    /// </summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType<AdminUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> SetActiveAsync(Guid id, SetUserActiveRequest request, CancellationToken cancellationToken) =>
        Ok(await adminUserService.SetActiveAsync(id, request, cancellationToken));
}
