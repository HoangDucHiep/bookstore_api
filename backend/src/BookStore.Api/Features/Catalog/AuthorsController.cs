using BookStore.Application.Catalog;
using BookStore.Application.Catalog.Authors;
using BookStore.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Catalog;

[ApiController]
[Route("api/v1/authors")]
public class AuthorsController(IAuthorService authorService) : ControllerBase
{
    /// <summary>Danh sách tác giả công khai (phân trang: page, pageSize mặc định 20, tối đa 100).</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<AuthorResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ListAsync([FromQuery] CatalogListQuery query, CancellationToken cancellationToken) =>
        Ok(await authorService.ListAsync(query, cancellationToken));

    /// <summary>Xem chi tiết một tác giả theo ID.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<AuthorResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Ok(await authorService.GetAsync(id, cancellationToken));
}
