using BookStore.Application.Catalog;
using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStore.Application.Reviews;

/// <summary>
/// Kiểm duyệt review của Admin (REV-6). Tuân thủ đúng thứ tự khóa để tránh đọc sai trạng thái khi tính lại điểm:
/// (1) khóa dòng Book bằng <see cref="BookLocking.TryLockBookForUpdateAsync"/>, (2) đổi Status và lưu,
/// (3) gọi <see cref="IBookRatingService.RecalculateAsync"/>, (4) commit rồi invalidate cache sách.
/// </summary>
public class AdminReviewService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IBookRatingService ratingService,
    ICatalogCache catalogCache,
    ILogger<AdminReviewService> logger) : IAdminReviewService
{
    public async Task<AdminReviewResponse> SetVisibilityAsync(
        Guid reviewId, SetReviewVisibilityRequest request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            throw new UnauthorizedException("Chưa đăng nhập.");

        var now = clock.UtcNow;

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);

        // Đọc BookId với AsNoTracking trước khi khóa để không giữ entity Review cũ trong change tracker
        // nếu có thao tác song song sửa/xóa review trước khi ta lấy được khóa dòng Book.
        var bookId = await db.Reviews.AsNoTracking()
            .Where(r => r.Id == reviewId)
            .Select(r => (Guid?)r.BookId)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy đánh giá.");

        // Sách đã xóa mềm vẫn cần khóa và tính lại rating khi Admin ẩn/hiện review của sách đó.
        if (!await db.TryLockBookForUpdateAsync(bookId, includeDeleted: true, cancellationToken))
            throw new NotFoundException("Không tìm thấy sách.");

        var review = await db.Reviews.SingleOrDefaultAsync(r => r.Id == reviewId, cancellationToken)
                     ?? throw new NotFoundException("Không tìm thấy đánh giá.");

        review.SetStatus(request.Status!.Value, now);
        await db.SaveChangesAsync(cancellationToken);

        await ratingService.RecalculateAsync(bookId, cancellationToken);

        var reviewerName = await db.Users.AsNoTracking()
            .Where(u => u.Id == review.UserId)
            .Select(u => u.FullName)
            .SingleAsync(cancellationToken);

        var response = new AdminReviewResponse(
            review.Id, review.BookId, review.UserId, review.OrderId, reviewerName,
            review.Rating, review.Title, review.Content, review.Status, review.CreatedAt, review.UpdatedAt);

        await transaction.CommitAsync(CancellationToken.None);

        catalogCache.InvalidateBooksBestEffort(logger, "sau khi đổi trạng thái hiển thị review");
        return response;
    }
}
