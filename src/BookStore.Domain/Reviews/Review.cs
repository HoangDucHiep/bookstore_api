using BookStore.Domain.Common;

namespace BookStore.Domain.Reviews;

/// <summary>
/// Đánh giá 1–5 sao của một Customer cho một Book (mỗi cặp user + sách tối đa một dòng), gắn với đơn Completed đã mua sách.
/// Review bị ẩn (Hidden Review) không tính vào điểm trung bình và tác giả không sửa được.
/// </summary>
public class Review
{
    public const int MinRating = 1;
    public const int MaxRating = 5;
    public const int TitleMaxLength = 200;
    public const int ContentMaxLength = 2000;

    private Review() { }

    public Guid Id { get; private set; }
    public Guid BookId { get; private set; }
    public Guid UserId { get; private set; }

    /// <summary>Đơn Completed gần nhất của user chứa sách tại lúc viết review (bằng chứng Verified Purchase).</summary>
    public Guid OrderId { get; private set; }

    public int Rating { get; private set; }
    public string? Title { get; private set; }
    public string? Content { get; private set; }
    public ReviewStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static Review Create(
        Guid userId, Guid bookId, Guid orderId, int rating, string? title, string? content, DateTime now)
    {
        if (userId == Guid.Empty)
            throw new DomainException("Người dùng không hợp lệ.");
        if (bookId == Guid.Empty)
            throw new DomainException("Sách không hợp lệ.");
        if (orderId == Guid.Empty)
            throw new DomainException("Đơn hàng không hợp lệ.");

        var review = new Review
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            BookId = bookId,
            OrderId = orderId,
            Status = ReviewStatus.Visible,
            CreatedAt = now,
        };
        review.Apply(rating, title, content, now);
        return review;
    }

    /// <summary>Tác giả sửa review của mình; review đang bị ẩn thì không sửa được.</summary>
    public void Edit(int rating, string? title, string? content, DateTime now)
    {
        if (Status == ReviewStatus.Hidden)
            throw new DomainException("Review đã bị ẩn nên không thể chỉnh sửa.");
        Apply(rating, title, content, now);
    }

    /// <summary>Review đang bị ẩn không được tự xóa, nếu không tác giả có thể xóa rồi viết lại để né kiểm duyệt.</summary>
    public void EnsureCanDelete()
    {
        if (Status == ReviewStatus.Hidden)
            throw new DomainException("Review đã bị ẩn nên không thể xóa.");
    }

    /// <summary>Kiểm duyệt của Admin; chỉ đổi trạng thái, việc tính lại điểm sách do người gọi đảm nhiệm.</summary>
    public void SetStatus(ReviewStatus status, DateTime now)
    {
        if (!Enum.IsDefined(status))
            throw new DomainException("Trạng thái review không hợp lệ.");
        Status = status;
        UpdatedAt = now;
    }

    private void Apply(int rating, string? title, string? content, DateTime now)
    {
        if (rating is < MinRating or > MaxRating)
            throw new DomainException($"Điểm đánh giá phải từ {MinRating} đến {MaxRating}.");

        var trimmedTitle = TrimToNull(title);
        if (trimmedTitle is { Length: > TitleMaxLength })
            throw new DomainException($"Tiêu đề đánh giá tối đa {TitleMaxLength} ký tự.");

        var trimmedContent = TrimToNull(content);
        if (trimmedContent is { Length: > ContentMaxLength })
            throw new DomainException($"Nội dung đánh giá tối đa {ContentMaxLength} ký tự.");

        Rating = rating;
        Title = trimmedTitle;
        Content = trimmedContent;
        UpdatedAt = now;
    }

    private static string? TrimToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
