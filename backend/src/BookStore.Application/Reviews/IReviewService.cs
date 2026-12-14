namespace BookStore.Application.Reviews;

public interface IReviewService
{
    /// <summary>Công khai: review không bị ẩn của sách (đã xóa mềm thì NotFound; ngừng bán vẫn xem được).</summary>
    Task<BookReviewsResponse> ListAsync(Guid bookId, ReviewListQuery query, CancellationToken cancellationToken);

    /// <summary>Review của chính người gọi (kể cả đang bị ẩn); chưa có hoặc sách đã xóa mềm thì NotFound.</summary>
    Task<MyReviewResponse> GetMineAsync(Guid bookId, CancellationToken cancellationToken);

    /// <summary>Verified Purchase: cần đơn Completed của chính người gọi chứa sách (ForbiddenException nếu không); đã có review thì ConflictException.</summary>
    Task<ReviewResponse> CreateAsync(Guid bookId, ReviewRequest request, CancellationToken cancellationToken);

    /// <summary>Sửa review của chính mình; review không tồn tại hoặc của người khác thì NotFound, đang bị ẩn thì DomainException.</summary>
    Task<ReviewResponse> UpdateAsync(Guid reviewId, ReviewRequest request, CancellationToken cancellationToken);

    /// <summary>Xóa cứng review của chính mình; của người khác thì NotFound, đang bị ẩn thì DomainException (422); sau khi xóa được viết lại.</summary>
    Task DeleteAsync(Guid reviewId, CancellationToken cancellationToken);
}
