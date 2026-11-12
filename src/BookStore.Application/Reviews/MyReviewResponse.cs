namespace BookStore.Application.Reviews;

/// <summary>Review của chính người gọi, kể cả khi đang bị ẩn (khác review công khai, có cờ IsHidden).</summary>
public record MyReviewResponse(
    Guid Id, Guid BookId, int Rating, string? Comment, string ReviewerName, bool IsHidden, DateTime CreatedAt, DateTime UpdatedAt);
