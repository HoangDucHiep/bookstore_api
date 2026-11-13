namespace BookStore.Application.Reviews;

/// <summary>Yêu cầu ẩn hoặc hiện lại một review (IsHidden = true để ẩn, false để hiện lại).</summary>
public record SetReviewVisibilityRequest(bool? IsHidden);
