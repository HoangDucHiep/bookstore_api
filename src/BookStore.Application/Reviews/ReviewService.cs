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
    public async Task<BookReviewsResponse> ListAsync(Guid bookId, ReviewListQuery query, CancellationToken cancellationToken)
    {
        // Ba lần đọc (sách tồn tại, summary, trang review) phải cùng một ảnh chụp dữ liệu: REPEATABLE READ cho PostgreSQL
        // đọc mọi truy vấn từ snapshot lấy ở câu đầu tiên, nên tổng số, phân bố, trung bình và các dòng không lệch nhau
        // khi có review được ghi song song. Giao dịch chỉ đọc nên không khóa và không bao giờ gây lỗi tuần tự hóa.
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        if (!await db.Books.AsNoTracking().AnyAsync(b => b.Id == bookId, cancellationToken))
            throw new NotFoundException("Không tìm thấy sách.");

        var summary = await db.GetVisibleRatingSummaryAsync(bookId, cancellationToken);

        var visible = db.Reviews.AsNoTracking().Where(r => r.BookId == bookId && !r.IsHidden);
        // Id là khóa phụ cuối cùng để thứ tự trang ổn định khi nhiều review cùng sao và cùng thời điểm.
        var ordered = ReviewSortBy.IsRating(query.Sort)
            ? visible.OrderByDescending(r => r.Rating).ThenByDescending(r => r.CreatedAt).ThenBy(r => r.Id)
            : visible.OrderByDescending(r => r.CreatedAt).ThenBy(r => r.Id);

        var items = await ordered
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(r => new ReviewResponse(
                r.Id, r.BookId, r.Rating, r.Comment,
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
                       r.Id, r.BookId, r.Rating, r.Comment,
                       db.Users.Where(u => u.Id == r.UserId).Select(u => u.FullName).First(),
                       r.IsHidden, r.CreatedAt, r.UpdatedAt))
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

        if (!await HasCompletedOrderWithBookAsync(userId, bookId, cancellationToken))
            throw new ForbiddenException("Chỉ khách đã mua sách này (đơn đã hoàn thành) mới được đánh giá.");

        // Khóa Book khiến hai request của cùng một user chạy tuần tự nên kiểm tra này đủ; unique index bên dưới là chốt chặn cuối.
        if (await db.Reviews.AsNoTracking().AnyAsync(r => r.UserId == userId && r.BookId == bookId, cancellationToken))
            throw new ConflictException("Bạn đã đánh giá sách này rồi.");

        var review = Review.Create(userId, bookId, request.Rating, request.Comment, now);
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

    public async Task<ReviewResponse> UpdateMineAsync(Guid bookId, ReviewRequest request, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var now = clock.UtcNow;

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await LockBookOrThrowAsync(bookId, cancellationToken);

        var review = await db.Reviews.SingleOrDefaultAsync(r => r.UserId == userId && r.BookId == bookId, cancellationToken)
                     ?? throw new NotFoundException("Bạn chưa đánh giá sách này.");
        review.Edit(request.Rating, request.Comment, now);
        await db.SaveChangesAsync(cancellationToken);

        await ratingService.RecalculateAsync(bookId, cancellationToken);
        var response = await ToResponseAsync(review, cancellationToken);
        await transaction.CommitAsync(CancellationToken.None);

        InvalidateBookCache();
        return response;
    }

    public async Task DeleteMineAsync(Guid bookId, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await LockBookOrThrowAsync(bookId, cancellationToken);

        var review = await db.Reviews.SingleOrDefaultAsync(r => r.UserId == userId && r.BookId == bookId, cancellationToken)
                     ?? throw new NotFoundException("Bạn chưa đánh giá sách này.");
        review.EnsureCanDelete();
        db.Reviews.Remove(review);
        await db.SaveChangesAsync(cancellationToken);

        await ratingService.RecalculateAsync(bookId, cancellationToken);
        await transaction.CommitAsync(CancellationToken.None);

        InvalidateBookCache();
    }

    private async Task LockBookOrThrowAsync(Guid bookId, CancellationToken cancellationToken)
    {
        if (!await db.TryLockBookForUpdateAsync(bookId, includeDeleted: false, cancellationToken))
            throw new NotFoundException("Không tìm thấy sách.");
    }

    private Task<bool> HasCompletedOrderWithBookAsync(Guid userId, Guid bookId, CancellationToken cancellationToken) =>
        db.Orders.AsNoTracking().AnyAsync(
            o => o.UserId == userId && o.Status == OrderStatus.Completed && o.Items.Any(i => i.BookId == bookId),
            cancellationToken);

    private async Task<ReviewResponse> ToResponseAsync(Review review, CancellationToken cancellationToken)
    {
        var name = await db.Users.AsNoTracking().Where(u => u.Id == review.UserId)
            .Select(u => u.FullName).SingleAsync(cancellationToken);
        return new ReviewResponse(review.Id, review.BookId, review.Rating, review.Comment, name, review.CreatedAt, review.UpdatedAt);
    }

    private Guid RequireUserId() => currentUser.UserId ?? throw new UnauthorizedException("Chưa đăng nhập.");

    // AverageRating/ReviewCount đã đổi nên cache sách phải đọc lại; lỗi cache không được làm hỏng review đã commit (cache tự hết hạn theo TTL).
    private void InvalidateBookCache()
    {
        try
        {
            catalogCache.Invalidate(CatalogCacheRegion.Books);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không invalidate được cache sách sau khi ghi review.");
        }
    }
}
