namespace BookStore.Application.Reviews;

public interface IBookRatingService
{
    /// <summary>
    /// Tính lại Book.AverageRating và Book.ReviewCount bằng một truy vấn tổng hợp trên các review không bị ẩn (không cộng/trừ dồn),
    /// rồi ghi vào Book. Phải gọi trong transaction của người gọi (ném InvalidOperationException nếu chưa có);
    /// Ticket #25 (Admin ẩn/hiện review) PHẢI theo đúng thứ tự: (1) khóa dòng Book bằng <c>TryLockBookForUpdateAsync</c> trước hết,
    /// (2) đổi cờ Hidden của review và lưu, (3) gọi hàm này, (4) commit rồi invalidate cache sách. Đổi cờ khi chưa khóa Book
    /// có thể bị một lần tính lại song song đọc phải trạng thái cũ.
    /// Hàm tự khóa dòng Book (khóa lại khi đã giữ là vô hại) nên mọi người ghi review cùng sách chạy tuần tự. Không commit, không invalidate cache.
    /// </summary>
    Task<RatingSummary> RecalculateAsync(Guid bookId, CancellationToken cancellationToken);
}
