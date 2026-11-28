using BookStore.Application.Catalog.Books.Images;
using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStore.Application.Profile;

public class ProfileService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IFileStorage storage,
    IImageProcessor imageProcessor,
    ILogger<ProfileService> logger) : IProfileService
{
    public const int AvatarMaxLongSide = 512;

    public async Task<ProfileResponse> GetAsync(CancellationToken cancellationToken) =>
        ToResponse(await LoadUserAsync(asNoTracking: true, cancellationToken));

    public async Task<ProfileResponse> UpdateAsync(UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var user = await LoadUserAsync(asNoTracking: false, cancellationToken);
        user.UpdateProfile(request.FullName, request.Phone);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(user);
    }

    public async Task<ProfileResponse> UploadAvatarAsync(Stream content, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var bytes = await ImageUploadRules.ReadValidatedAsync(content, cancellationToken);
        // Decode + resize tốn CPU nên làm trước khi giữ khóa dòng User.
        var processed = await imageProcessor.ProcessSingleAsync(bytes, AvatarMaxLongSide, cancellationToken);

        string? oldAvatarUrl;
        string? newAvatarUrl = null;
        User user;

        await using (var transaction = await db.BeginTransactionAsync(cancellationToken))
        {
            // Khóa dòng User (SELECT ... FOR UPDATE) để các request upload/xóa song song chạy tuần tự,
            // đảm bảo chỉ còn một AvatarUrl và mọi file cũ đều được dọn.
            user = await LockUserAsync(userId, cancellationToken);
            oldAvatarUrl = user.AvatarUrl;

            try
            {
                await using var imageStream = new MemoryStream(processed);
                newAvatarUrl = await storage.SaveAsync(
                    $"avatars/{Guid.NewGuid()}.webp", imageStream, "image/webp", cancellationToken);
                user.UpdateAvatar(newAvatarUrl);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                // DB chưa cập nhật được thì dọn file mới để không để lại file mồ côi trên storage.
                await DeleteFileBestEffortAsync(newAvatarUrl);
                throw;
            }
        }

        // Chỉ xóa ảnh cũ sau khi DB đã commit; lỗi storage không làm hỏng request vì URL mới đã lưu.
        await DeleteFileBestEffortAsync(oldAvatarUrl);
        return ToResponse(user);
    }

    public async Task DeleteAvatarAsync(CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        string? oldAvatarUrl;

        await using (var transaction = await db.BeginTransactionAsync(cancellationToken))
        {
            var user = await LockUserAsync(userId, cancellationToken);
            oldAvatarUrl = user.AvatarUrl;
            if (oldAvatarUrl is null)
                return;

            user.RemoveAvatar();
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        await DeleteFileBestEffortAsync(oldAvatarUrl);
    }

    private Guid RequireUserId() =>
        currentUser.UserId ?? throw new UnauthorizedException("Chưa đăng nhập.");

    private async Task<User> LoadUserAsync(bool asNoTracking, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var query = asNoTracking ? db.Users.AsNoTracking() : db.Users;
        // Token còn hạn nhưng user đã bị xóa: coi như không tồn tại.
        return await query.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
               ?? throw new NotFoundException("Không tìm thấy tài khoản.");
    }

    private async Task<User> LockUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Users
            .FromSqlInterpolated($"""SELECT * FROM "Users" WHERE "Id" = {userId} FOR UPDATE""")
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Không tìm thấy tài khoản.");

    private async Task DeleteFileBestEffortAsync(string? url)
    {
        if (url is null)
            return;

        try
        {
            await storage.DeleteAsync(url, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không xóa được file ảnh đại diện {Url} trên storage", url);
        }
    }

    private static ProfileResponse ToResponse(User u) =>
        new(u.Id, u.Email, u.FullName, u.Phone, u.AvatarUrl, u.Role.ToString(), u.EmailConfirmed, u.CreatedAt);
}
