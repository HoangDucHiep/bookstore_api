using BookStore.Application.Catalog;
using BookStore.Application.Catalog.Authors;
using BookStore.Application.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Catalog;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/admin/authors")]
public class AdminAuthorsController(IAuthorService authorService) : ControllerBase
{
    private const string GetRouteName = "GetAdminAuthor";

    /// <summary>Danh sách tác giả cho Admin (phân trang).</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<AuthorResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListAsync([FromQuery] CatalogListQuery query, CancellationToken cancellationToken) =>
        Ok(await authorService.ListAsync(query, cancellationToken));

    /// <summary>Xem chi tiết một tác giả (Admin).</summary>
    [HttpGet("{id:guid}", Name = GetRouteName)]
    [ProducesResponseType<AuthorResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Ok(await authorService.GetAsync(id, cancellationToken));

    /// <summary>Tạo tác giả mới (tên là duy nhất).</summary>
    [HttpPost]
    [ProducesResponseType<AuthorResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateAsync(AuthorRequest request, CancellationToken cancellationToken)
    {
        var created = await authorService.CreateAsync(request, cancellationToken);
        return CreatedAtRoute(GetRouteName, new { id = created.Id }, created);
    }

    /// <summary>Cập nhật thông tin tác giả.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<AuthorResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateAsync(Guid id, AuthorRequest request, CancellationToken cancellationToken) =>
        Ok(await authorService.UpdateAsync(id, request, cancellationToken));

    /// <summary>Xóa tác giả; trả 409 nếu đang được tham chiếu.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await authorService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
