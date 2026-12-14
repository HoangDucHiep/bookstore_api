using BookStore.Application.Catalog;
using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Reviews;

public class BookRatingService(IAppDbContext db) : IBookRatingService
{
    public async Task<RatingSummary> RecalculateAsync(Guid bookId, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Tính lại điểm sách phải chạy trong transaction của thao tác ghi review.");

        // Sách đã xóa mềm vẫn được tính lại (ví dụ Admin ẩn review của sách đã xóa).
        if (!await db.TryLockBookForUpdateAsync(bookId, includeDeleted: true, cancellationToken))
            throw new NotFoundException("Không tìm thấy sách.");

        var summary = await db.GetVisibleRatingSummaryAsync(bookId, cancellationToken);

        // ExecuteUpdate (không qua change tracker) nên không so khớp xmin cũ, không làm hỏng PUT Book đang xử lý
        // và không ghi đè các cột khác. Chỉ ghi khi giá trị đổi để dòng không đổi phiên bản (xmin) vô ích:
        // PUT Book giữ xmin cũ chỉ bị từ chối khi điểm sách thật sự đổi, giống cách checkout đổi Stock.
        await db.Books.IgnoreQueryFilters()
            .Where(b => b.Id == bookId && (b.AverageRating != summary.AverageRating || b.ReviewCount != summary.ReviewCount))
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.AverageRating, summary.AverageRating)
                .SetProperty(b => b.ReviewCount, summary.ReviewCount), cancellationToken);

        return summary;
    }
}
