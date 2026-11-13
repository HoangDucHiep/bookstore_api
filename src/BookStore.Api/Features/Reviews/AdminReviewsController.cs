using BookStore.Application.Reviews;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Reviews;

/// <summary>Kiểm duyệt review của Admin (REV-6).</summary>
[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/admin/reviews")]
public class AdminReviewsController(IAdminReviewService adminReviewService) : ControllerBase
{
    /// <summary>Ẩn hoặc hiện lại review vi phạm và tính lại điểm trung bình, số lượt đánh giá của sách.</summary>
    [HttpPut("{id:guid}/visibility")]
    [ProducesResponseType<AdminReviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetVisibilityAsync(
        Guid id, SetReviewVisibilityRequest request, CancellationToken cancellationToken) =>
        Ok(await adminReviewService.SetVisibilityAsync(id, request, cancellationToken));
}
