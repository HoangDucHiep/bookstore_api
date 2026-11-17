using BookStore.Application.Auth;
using BookStore.Application.Catalog;
using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Common.Models;
using BookStore.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Users;

public class AdminUserService(IAppDbContext db, IClock clock, IRefreshTokenRevoker refreshTokenRevoker) : IAdminUserService
{
    public Task<PagedResult<AdminUserResponse>> ListAsync(AdminUserListQuery query, CancellationToken cancellationToken)
    {
        var users = db.Users.AsNoTracking();

        if (query.Role is { } role)
            users = users.Where(u => u.Role == role);

        if (query.IsActive is { } isActive)
            users = users.Where(u => u.IsActive == isActive);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            users = users.Where(u => u.Email.Contains(term) || u.FullName.ToLower().Contains(term));
        }

        return users
            .OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Id)
            .Select(u => new AdminUserResponse(
                u.Id, u.Email, u.FullName, u.Phone, u.Role, u.EmailConfirmed, u.IsActive, u.CreatedAt))
            .ToPagedResultAsync(query.Page, query.PageSize, cancellationToken);
    }

    public async Task<AdminUserResponse> SetActiveAsync(Guid userId, SetUserActiveRequest request, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
                   ?? throw new NotFoundException("Không tìm thấy người dùng.");

        if (request.IsActive!.Value)
        {
            user.Unlock();
            await db.SaveChangesAsync(cancellationToken);
            return ToResponse(user);
        }

        user.Lock();

        // Khóa và thu hồi refresh token commit cùng nhau. Một refresh song song đã đọc IsActive = true trước đó
        // có thể vẫn phát được một token mới, nhưng token đó bị từ chối ngay lần dùng kế tiếp vì refresh luôn
        // đọc lại CanSignIn; access token đã phát còn sống tối đa 15 phút (hạn chế đã biết).
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await refreshTokenRevoker.RevokeAllAsync(user.Id, clock.UtcNow);
        await transaction.CommitAsync(CancellationToken.None);
        return ToResponse(user);
    }

    private static AdminUserResponse ToResponse(User user) =>
        new(user.Id, user.Email, user.FullName, user.Phone, user.Role, user.EmailConfirmed, user.IsActive, user.CreatedAt);
}
