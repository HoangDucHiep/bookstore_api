using System.Data;
using BookStore.Application.Catalog;
using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Common.Models;
using BookStore.Domain.Orders;
using BookStore.Domain.Reviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStore.Application.Reviews;

/// <summary>
/// Review (REV-1..REV-5). Mọi thao tác ghi chạy trong một transaction: khóa dòng Book trước hết, ghi review,
/// tính lại điểm sách bằng <see cref="IBookRatingService"/>, commit, rồi mới invalidate cache.
/// Sách đã xóa mềm (Deleted Book) coi như không tồn tại với mọi endpoint review (404); sách ngừng bán thì review vẫn hoạt động bình thường.
/// </summary>
public class ReviewService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IBookRatingService ratingService,
    ICatalogCache catalogCache,
    ILogger<ReviewService> logger) : IReviewService
{
    private const string ReviewNotFound = "Không tìm thấy đánh giá.";

    public async Task<BookReviewsResponse> ListAsync(Guid bookId, ReviewListQuery query, CancellationToken cancellationToken)
    {
        // Ba lần đọc (sách tồn tại, summary, trang review) phải cùng một ảnh chụp dữ liệu: REPEATABLE READ cho PostgreSQL
        // đọc mọi truy vấn từ snapshot lấy ở câu đầu tiên, nên tổng số, phân bố, trung bình và các dòng không lệch nhau
        // khi có review được ghi song song. Giao dịch chỉ đọc nên không khóa và không bao giờ gây lỗi tuần tự hóa.
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        if (!await db.Books.AsNoTracking().AnyAsync(b => b.Id == bookId, cancellationToken))
            throw new NotFoundException("Không tìm thấy sách.");

        var summary = await db.GetVisibleRatingSummaryAsync(bookId, cancellationToken);

        var visible = db.Reviews.AsNoTracking().Where(r => r.BookId == bookId && r.Status == ReviewStatus.Visible);
        // Id là khóa phụ cuối cùng để thứ tự trang ổn định khi nhiều review cùng sao và cùng thời điểm.
        var ordered = ReviewSortBy.IsRating(query.Sort)
            ? visible.OrderByDescending(r => r.Rating).ThenByDescending(r => r.CreatedAt).ThenBy(r => r.Id)
            : visible.OrderByDescending(r => r.CreatedAt).ThenBy(r => r.Id);

        var items = await ordered
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(r => new ReviewResponse(
                r.Id, r.BookId, r.Rating, r.Title, r.Content,
                db.Users.Where(u => u.Id == r.UserId).Select(u => u.FullName).First(),
                r.CreatedAt, r.UpdatedAt))
            .ToListAsync(cancellationToken);

        return new BookReviewsResponse(new PagedResult<ReviewResponse>(items, query.Page, query.PageSize, summary.ReviewCount), summary);
    }

    public async Task<MyReviewResponse> GetMineAsync(Guid bookId, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        if (!await db.Books.AsNoTracking().AnyAsync(b => b.Id == bookId, cancellationToken))
            throw new NotFoundException("Không tìm thấy sách.");

        return await db.Reviews.AsNoTracking()
                   .Where(r => r.UserId == userId && r.BookId == bookId)
                   .Select(r => new MyReviewResponse(
                       r.Id, r.BookId, r.OrderId, r.Rating, r.Title, r.Content,
                       db.Users.Where(u => u.Id == r.UserId).Select(u => u.FullName).First(),
                       r.Status, r.CreatedAt, r.UpdatedAt))
                   .SingleOrDefaultAsync(cancellationToken)
               ?? throw new NotFoundException("Bạn chưa đánh giá sách này.");
    }

    public async Task<ReviewResponse> CreateAsync(Guid bookId, ReviewRequest request, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var now = clock.UtcNow;

        // Exception trước commit làm transaction bị dispose chưa commit = rollback toàn bộ.
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await LockBookOrThrowAsync(bookId, cancellationToken);

        var orderId = await FindLatestCompletedOrderWithBookAsync(userId, bookId, cancellationToken)
                      ?? throw new ForbiddenException("Chỉ khách đã mua sách này (đơn đã hoàn thành) mới được đánh giá.");

        // Khóa Book khiến hai request của cùng một user chạy tuần tự nên kiểm tra này đủ; unique index bên dưới là chốt chặn cuối.
        if (await db.Reviews.AsNoTracking().AnyAsync(r => r.UserId == userId && r.BookId == bookId, cancellationToken))
            throw new ConflictException("Bạn đã đánh giá sách này rồi.");

        var review = Review.Create(userId, bookId, orderId, request.Rating, request.Title, request.Content, now);
        db.Reviews.Add(review);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (CatalogDbErrors.IsUniqueViolation(ex))
        {
            throw new ConflictException("Bạn đã đánh giá sách này rồi.");
        }

        await ratingService.RecalculateAsync(bookId, cancellationToken);
        var response = await ToResponseAsync(review, cancellationToken);
        // Không truyền token khi commit: hủy request đúng lúc này không được để lại trạng thái commit mập mờ.
        await transaction.CommitAsync(CancellationToken.None);

        InvalidateBookCache();
        return response;
    }

    public async Task<ReviewResponse> UpdateAsync(Guid reviewId, ReviewRequest request, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var now = clock.UtcNow;

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        var review = await LockAndLoadOwnReviewAsync(reviewId, userId, cancellationToken);

        review.Edit(request.Rating, request.Title, request.Content, now);
        await db.SaveChangesAsync(cancellationToken);

        await ratingService.RecalculateAsync(review.BookId, cancellationToken);
        var response = await ToResponseAsync(review, cancellationToken);
        await transaction.CommitAsync(CancellationToken.None);

        InvalidateBookCache();
        return response;
    }

    public async Task DeleteAsync(Guid reviewId, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        var review = await LockAndLoadOwnReviewAsync(reviewId, userId, cancellationToken);

        review.EnsureCanDelete();
        db.Reviews.Remove(review);
        await db.SaveChangesAsync(cancellationToken);

        await ratingService.RecalculateAsync(review.BookId, cancellationToken);
        await transaction.CommitAsync(CancellationToken.None);

        InvalidateBookCache();
    }

    /// <summary>
    /// Giữ lock order Book → Review: đọc BookId không tracking, khóa dòng Book, rồi mới load review để sửa.
    /// Review của người khác trả NotFound như review không tồn tại để không lộ sự tồn tại của nó.
    /// </summary>
    private async Task<Review> LockAndLoadOwnReviewAsync(Guid reviewId, Guid userId, CancellationToken cancellationToken)
    {
        var bookId = await db.Reviews.AsNoTracking()
                         .Where(r => r.Id == reviewId && r.UserId == userId)
                         .Select(r => (Guid?)r.BookId)
                         .SingleOrDefaultAsync(cancellationToken)
                     ?? throw new NotFoundException(ReviewNotFound);

        await LockBookOrThrowAsync(bookId, cancellationToken);

        // Đọc lại sau khi có khóa: review có thể đã bị xóa bởi request song song trong lúc chờ khóa.
        return await db.Reviews.SingleOrDefaultAsync(r => r.Id == reviewId && r.UserId == userId, cancellationToken)
               ?? throw new NotFoundException(ReviewNotFound);
    }

    private async Task LockBookOrThrowAsync(Guid bookId, CancellationToken cancellationToken)
    {
        if (!await db.TryLockBookForUpdateAsync(bookId, includeDeleted: false, cancellationToken))
            throw new NotFoundException("Không tìm thấy sách.");
    }

    // PRD: Review.OrderId = đơn Completed gần nhất chứa sách. Completed là trạng thái cuối nên UpdatedAt chính là lúc hoàn tất.
    private Task<Guid?> FindLatestCompletedOrderWithBookAsync(Guid userId, Guid bookId, CancellationToken cancellationToken) =>
        db.Orders.AsNoTracking()
            .Where(o => o.UserId == userId && o.Status == OrderStatus.Completed && o.Items.Any(i => i.BookId == bookId))
            .OrderByDescending(o => o.UpdatedAt).ThenByDescending(o => o.Id)
            .Select(o => (Guid?)o.Id)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<ReviewResponse> ToResponseAsync(Review review, CancellationToken cancellationToken)
    {
        var name = await db.Users.AsNoTracking().Where(u => u.Id == review.UserId)
            .Select(u => u.FullName).SingleAsync(cancellationToken);
        return new ReviewResponse(
            review.Id, review.BookId, review.Rating, review.Title, review.Content, name, review.CreatedAt, review.UpdatedAt);
    }

    private Guid RequireUserId() => currentUser.UserId ?? throw new UnauthorizedException("Chưa đăng nhập.");

    // AverageRating/ReviewCount đã đổi nên cache sách phải đọc lại; lỗi cache không được làm hỏng review đã commit (cache tự hết hạn theo TTL).
    private void InvalidateBookCache() =>
        catalogCache.InvalidateBooksBestEffort(logger, "sau khi ghi review");
}
