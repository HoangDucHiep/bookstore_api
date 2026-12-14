using BookStore.Application.Catalog;
using BookStore.Application.Catalog.Publishers;
using BookStore.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Catalog;

[ApiController]
[Route("api/v1/publishers")]
public class PublishersController(IPublisherService publisherService) : ControllerBase
{
    /// <summary>Danh sách nhà xuất bản công khai (phân trang: page, pageSize mặc định 20, tối đa 100).</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<PublisherResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ListAsync([FromQuery] CatalogListQuery query, CancellationToken cancellationToken) =>
        Ok(await publisherService.ListAsync(query, cancellationToken));

    /// <summary>Xem chi tiết một nhà xuất bản theo ID.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<PublisherResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Ok(await publisherService.GetAsync(id, cancellationToken));
}
