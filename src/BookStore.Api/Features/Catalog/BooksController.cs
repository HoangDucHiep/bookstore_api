using BookStore.Application.Catalog.Books;
using BookStore.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Catalog;

[ApiController]
[Route("api/v1/books")]
public class BooksController(IBookService bookService) : ControllerBase
{
    /// <summary>Tìm kiếm, lọc, sắp xếp và phân trang sách công khai (không gồm sách đã xóa; sách ngừng bán vẫn hiển thị kèm cờ isDiscontinued). Tham số inStock=true chỉ lấy sách còn tồn kho và chưa ngừng kinh doanh; inStock=false lấy sách hết hàng hoặc đã ngừng kinh doanh.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<BookListItemResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ListAsync([FromQuery] BookListQuery query, CancellationToken cancellationToken) =>
        Ok(await bookService.SearchAsync(query, cancellationToken));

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
