using BookStore.Application.Catalog;
using BookStore.Application.Catalog.Categories;
using BookStore.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Catalog;

[ApiController]
[Route("api/v1/categories")]
public class CategoriesController(ICategoryService categoryService) : ControllerBase
{
    /// <summary>Danh sách danh mục công khai (phân trang: page, pageSize mặc định 20, tối đa 100).</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<CategoryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ListAsync([FromQuery] CatalogListQuery query, CancellationToken cancellationToken) =>
        Ok(await categoryService.ListAsync(query, cancellationToken));

    /// <summary>Xem chi tiết một danh mục theo ID.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<CategoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Ok(await categoryService.GetAsync(id, cancellationToken));
}
