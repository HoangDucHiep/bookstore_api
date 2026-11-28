using BookStore.Application.Reviews;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Reviews;

[ApiController]
[Route("api/v1/books/{bookId:guid}/reviews")]
public class ReviewsController(IReviewService reviewService) : ControllerBase
{
    /// <summary>Danh sách review công khai của sách (không gồm review bị ẩn; sort=newest mặc định hoặc sort=rating; phân trang) kèm điểm trung bình và phân bố 1–5 sao.</summary>
    [HttpGet]
    [ProducesResponseType<BookReviewsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListAsync(Guid bookId, [FromQuery] ReviewListQuery query, CancellationToken cancellationToken) =>
        Ok(await reviewService.ListAsync(bookId, query, cancellationToken));

    /// <summary>Review của tôi cho sách, kể cả khi đang bị ẩn (có cờ isHidden).</summary>
    [HttpGet("mine")]
    [Authorize]
    [ProducesResponseType<MyReviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMineAsync(Guid bookId, CancellationToken cancellationToken) =>
        Ok(await reviewService.GetMineAsync(bookId, cancellationToken));

    /// <summary>Viết review cho sách đã mua (có đơn Completed chứa sách); mỗi người một review cho mỗi sách.</summary>
    [HttpPost]
    [Authorize]
    [ProducesResponseType<ReviewResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateAsync(Guid bookId, ReviewRequest request, CancellationToken cancellationToken)
    {
        var review = await reviewService.CreateAsync(bookId, request, cancellationToken);
        return Created($"/api/v1/books/{bookId}/reviews/mine", review);
    }

    /// <summary>Sửa review của tôi cho sách; review đang bị ẩn thì không sửa được.</summary>
    [HttpPut("mine")]
    [Authorize]
    [ProducesResponseType<ReviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateMineAsync(Guid bookId, ReviewRequest request, CancellationToken cancellationToken) =>
        Ok(await reviewService.UpdateMineAsync(bookId, request, cancellationToken));

    /// <summary>Xóa cứng review của tôi cho sách (review đang bị ẩn không xóa được); sau đó có thể viết review mới.</summary>
    [HttpDelete("mine")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DeleteMineAsync(Guid bookId, CancellationToken cancellationToken)
    {
        await reviewService.DeleteMineAsync(bookId, cancellationToken);
        return NoContent();
    }
}
