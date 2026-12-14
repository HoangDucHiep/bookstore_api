using BookStore.Domain.Reviews;

namespace BookStore.Application.Reviews;

/// <summary>Review của chính người gọi, kể cả khi đang bị ẩn (khác review công khai, có Status và OrderId).</summary>
public record MyReviewResponse(
    Guid Id, Guid BookId, Guid OrderId, int Rating, string? Title, string? Content, string ReviewerName,
    ReviewStatus Status, DateTime CreatedAt, DateTime UpdatedAt);
