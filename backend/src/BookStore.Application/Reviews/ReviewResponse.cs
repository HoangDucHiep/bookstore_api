namespace BookStore.Application.Reviews;

/// <summary>Review công khai: chỉ có tên hiển thị của người viết, không bao giờ có email hay Id người dùng.</summary>
public record ReviewResponse(
    Guid Id, Guid BookId, int Rating, string? Title, string? Content, string ReviewerName, DateTime CreatedAt, DateTime UpdatedAt);
