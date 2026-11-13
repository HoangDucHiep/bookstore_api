namespace BookStore.Application.Reviews;

/// <summary>Thông tin review trả cho Admin sau khi kiểm duyệt ẩn/hiện.</summary>
public record AdminReviewResponse(
    Guid Id,
    Guid BookId,
    Guid UserId,
    string ReviewerName,
    int Rating,
    string? Comment,
    bool IsHidden,
    DateTime CreatedAt,
    DateTime UpdatedAt);
