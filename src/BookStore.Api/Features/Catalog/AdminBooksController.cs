using BookStore.Application.Catalog;
using BookStore.Application.Catalog.Books;
using BookStore.Application.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Catalog;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/admin/books")]
public class AdminBooksController(IBookService bookService) : ControllerBase
{
    private const string GetRouteName = "GetAdminBook";

    /// <summary>Danh sách sách cho Admin (phân trang, không gồm sách đã xóa).</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<BookListItemResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListAsync([FromQuery] CatalogListQuery query, CancellationToken cancellationToken) =>
        Ok(await bookService.ListAsync(query, cancellationToken));

    /// <summary>Xem chi tiết một sách (Admin); sách đã xóa trả 404.</summary>
    [HttpGet("{id:guid}", Name = GetRouteName)]
    [ProducesResponseType<BookDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Ok(await bookService.GetAsync(id, cancellationToken));

    /// <summary>Tạo sách mới, gán một hoặc nhiều tác giả.</summary>
    [HttpPost]
    [ProducesResponseType<BookDetailResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateAsync(BookRequest request, CancellationToken cancellationToken)
    {
        var created = await bookService.CreateAsync(request, cancellationToken);
        return CreatedAtRoute(GetRouteName, new { id = created.Id }, created);
    }

    /// <summary>Cập nhật sách (thay toàn bộ thông tin, kể cả danh sách tác giả).</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<BookDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateAsync(Guid id, BookRequest request, CancellationToken cancellationToken) =>
        Ok(await bookService.UpdateAsync(id, request, cancellationToken));

    /// <summary>Xóa mềm sách (Deleted Book): biến mất khỏi catalog công khai nhưng Order/Review cũ vẫn tham chiếu được.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await bookService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
