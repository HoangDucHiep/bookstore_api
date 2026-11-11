using BookStore.Domain.Common;

namespace BookStore.Domain.Reviews;

/// <summary>
/// Đánh giá 1–5 sao của một Customer cho một Book (mỗi cặp user + sách tối đa một dòng).
/// Review bị ẩn (Hidden Review) không tính vào điểm trung bình và tác giả không sửa được.
/// </summary>
public class Review
{
    public const int MinRating = 1;
    public const int MaxRating = 5;
    public const int CommentMaxLength = 2000;

    private Review() { }

    public Guid Id { get; private set; }
    public Guid BookId { get; private set; }
    public Guid UserId { get; private set; }
    public int Rating { get; private set; }
    public string? Comment { get; private set; }
    public bool IsHidden { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static Review Create(Guid userId, Guid bookId, int rating, string? comment, DateTime now)
    {
        if (userId == Guid.Empty)
            throw new DomainException("Người dùng không hợp lệ.");
        if (bookId == Guid.Empty)
            throw new DomainException("Sách không hợp lệ.");

        var review = new Review { Id = Guid.NewGuid(), UserId = userId, BookId = bookId, CreatedAt = now };
        review.Apply(rating, comment, now);
        return review;
    }

    /// <summary>Tác giả sửa review của mình; review đang bị ẩn thì không sửa được.</summary>
    public void Edit(int rating, string? comment, DateTime now)
    {
        if (IsHidden)
            throw new DomainException("Review đã bị ẩn nên không thể chỉnh sửa.");
        Apply(rating, comment, now);
    }

    /// <summary>Review đang bị ẩn không được tự xóa, nếu không tác giả có thể xóa rồi viết lại để né kiểm duyệt.</summary>
    public void EnsureCanDelete()
    {
        if (IsHidden)
            throw new DomainException("Review đã bị ẩn nên không thể xóa.");
    }

    /// <summary>Dành cho kiểm duyệt của Admin (ticket riêng); chỉ đổi cờ, việc tính lại điểm sách do người gọi đảm nhiệm.</summary>
    public void SetHidden(bool isHidden, DateTime now)
    {
        IsHidden = isHidden;
        UpdatedAt = now;
    }

    private void Apply(int rating, string? comment, DateTime now)
    {
        if (rating is < MinRating or > MaxRating)
            throw new DomainException($"Điểm đánh giá phải từ {MinRating} đến {MaxRating}.");

        var trimmed = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (trimmed is { Length: > CommentMaxLength })
            throw new DomainException($"Nội dung đánh giá tối đa {CommentMaxLength} ký tự.");

        Rating = rating;
        Comment = trimmed;
        UpdatedAt = now;
    }
}
