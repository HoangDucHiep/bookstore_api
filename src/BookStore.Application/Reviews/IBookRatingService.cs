namespace BookStore.Application.Reviews;

public interface IBookRatingService
{
    /// <summary>
    /// Tính lại Book.AverageRating và Book.ReviewCount bằng một truy vấn tổng hợp trên các review không bị ẩn (không cộng/trừ dồn),
    /// rồi ghi vào Book. Phải gọi trong transaction của người gọi (ném InvalidOperationException nếu chưa có);
    /// tự khóa dòng Book (khóa lại khi đã giữ là vô hại) nên mọi người ghi review cùng sách chạy tuần tự. Không commit, không invalidate cache.
    /// </summary>
    Task<RatingSummary> RecalculateAsync(Guid bookId, CancellationToken cancellationToken);
}
