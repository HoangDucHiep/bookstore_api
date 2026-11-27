using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Profile;

public class ProfileService(IAppDbContext db, ICurrentUser currentUser) : IProfileService
{
    public async Task<ProfileResponse> GetAsync(CancellationToken cancellationToken) =>
        ToResponse(await LoadUserAsync(asNoTracking: true, cancellationToken));

    public async Task<ProfileResponse> UpdateAsync(UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var user = await LoadUserAsync(asNoTracking: false, cancellationToken);
        user.UpdateProfile(request.FullName, request.Phone);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(user);
    }

    private async Task<User> LoadUserAsync(bool asNoTracking, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Chưa đăng nhập.");
        var query = asNoTracking ? db.Users.AsNoTracking() : db.Users;
        // Token còn hạn nhưng user đã bị xóa: coi như không tồn tại.
        return await query.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
               ?? throw new NotFoundException("Không tìm thấy tài khoản.");
    }

    private static ProfileResponse ToResponse(User u) =>
        new(u.Id, u.Email, u.FullName, u.Phone, u.Role.ToString(), u.EmailConfirmed, u.CreatedAt);
}
