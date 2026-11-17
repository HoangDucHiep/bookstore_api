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

    /// <summary>Review của tôi cho sách, kể cả khi đang bị ẩn (có status và orderId); dùng id trả về để sửa hoặc xóa qua /api/v1/reviews/{id}.</summary>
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
}
