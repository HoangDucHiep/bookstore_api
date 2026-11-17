using BookStore.Application.Reviews;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Reviews;

/// <summary>Tác giả sửa hoặc xóa review của chính mình theo id (PRD mục 7).</summary>
[ApiController]
[Authorize]
[Route("api/v1/reviews")]
public class MyReviewsController(IReviewService reviewService) : ControllerBase
{
    /// <summary>Sửa review của tôi; review của người khác trả 404, review đang bị ẩn trả 422.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<ReviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateAsync(Guid id, ReviewRequest request, CancellationToken cancellationToken) =>
        Ok(await reviewService.UpdateAsync(id, request, cancellationToken));

    /// <summary>Xóa cứng review của tôi (review đang bị ẩn không xóa được); sau đó có thể viết review mới cho sách.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await reviewService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
