using BookStore.Domain.Reviews;

namespace BookStore.Application.Reviews;

/// <summary>Yêu cầu ẩn hoặc hiện lại một review (status = Hidden để ẩn, Visible để hiện lại).</summary>
public record SetReviewVisibilityRequest(ReviewStatus? Status);
