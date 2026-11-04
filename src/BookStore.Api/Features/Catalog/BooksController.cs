using BookStore.Application.Catalog.Books;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Catalog;

[ApiController]
[Route("api/v1/books")]
public class BooksController(IBookService bookService) : ControllerBase
{
    /// <summary>Xem chi tiết sách theo ID (sách ngừng bán vẫn xem được kèm cờ isDiscontinued; sách đã xóa trả 404).</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<BookDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Ok(await bookService.GetAsync(id, cancellationToken));

    /// <summary>Xem chi tiết sách theo slug.</summary>
    [HttpGet("slug/{slug}")]
    [ProducesResponseType<BookDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBySlugAsync(string slug, CancellationToken cancellationToken) =>
        Ok(await bookService.GetBySlugAsync(slug, cancellationToken));
}
