namespace BookStore.Application.Reviews;

public interface IAdminReviewService
{
    /// <summary>Admin ẩn hoặc hiện lại một review; không tìm thấy review trả NotFoundException.</summary>
    Task<AdminReviewResponse> SetVisibilityAsync(
        Guid reviewId, SetReviewVisibilityRequest request, CancellationToken cancellationToken);
}
