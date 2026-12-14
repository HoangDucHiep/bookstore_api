using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Reviews;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Reviews;

internal static class ReviewQueries
{
    /// <summary>Một truy vấn GROUP BY trên review không bị ẩn của sách; số lượng, trung bình và phân bố cùng suy ra từ đây nên luôn khớp nhau.</summary>
    public static async Task<RatingSummary> GetVisibleRatingSummaryAsync(
        this IAppDbContext db, Guid bookId, CancellationToken cancellationToken)
    {
        var counts = await db.Reviews.AsNoTracking()
            .Where(r => r.BookId == bookId && r.Status == ReviewStatus.Visible)
            .GroupBy(r => r.Rating)
            .Select(g => new { Rating = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return RatingSummary.FromDistribution(counts.Select(c => KeyValuePair.Create(c.Rating, c.Count)));
    }
}
