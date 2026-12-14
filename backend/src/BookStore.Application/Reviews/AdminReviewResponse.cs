using BookStore.Domain.Reviews;

namespace BookStore.Application.Reviews;

/// <summary>Thông tin review trả cho Admin sau khi kiểm duyệt ẩn/hiện.</summary>
public record AdminReviewResponse(
    Guid Id,
    Guid BookId,
    Guid UserId,
    Guid OrderId,
    string ReviewerName,
    int Rating,
    string? Title,
    string? Content,
    ReviewStatus Status,
    DateTime CreatedAt,
    DateTime UpdatedAt);
