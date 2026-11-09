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

    /// <summary>Danh sách sách bán chạy công khai (phân trang, sắp xếp theo lượt bán giảm dần, mới nhất, ID; dùng cache).</summary>
    [HttpGet("best-sellers")]
    [ProducesResponseType<PagedResult<BookListItemResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetBestSellersAsync(
        [FromQuery] FeaturedBooksQuery query, CancellationToken cancellationToken) =>
        Ok(await bookService.GetBestSellersAsync(query, cancellationToken));

    /// <summary>Danh sách sách mới nhất công khai (phân trang, sắp xếp theo ngày tạo giảm dần, ID; dùng cache).</summary>
    [HttpGet("newest")]
    [ProducesResponseType<PagedResult<BookListItemResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetNewestAsync(
        [FromQuery] FeaturedBooksQuery query, CancellationToken cancellationToken) =>
        Ok(await bookService.GetNewestAsync(query, cancellationToken));

    /// <summary>Sách liên quan cùng danh mục (không gồm chính sách này và sách đã xóa; tối đa limit mặc định 8).</summary>
    [HttpGet("{id:guid}/related")]
    [ProducesResponseType<IReadOnlyList<BookListItemResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRelatedAsync(
        Guid id, [FromQuery] RelatedBooksQuery query, CancellationToken cancellationToken) =>
        Ok(await bookService.GetRelatedAsync(id, query, cancellationToken));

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
