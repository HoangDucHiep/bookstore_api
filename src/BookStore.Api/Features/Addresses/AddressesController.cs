using BookStore.Application.Addresses;
using BookStore.Application.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Addresses;

[ApiController]
[Authorize]
[Route("api/v1/me/addresses")]
public class AddressesController(IAddressService addressService) : ControllerBase
{
    /// <summary>Danh sách địa chỉ của tôi, mặc định lên đầu (page, pageSize mặc định 20, tối đa 100).</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<AddressResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ListAsync([FromQuery] AddressListQuery query, CancellationToken cancellationToken) =>
        Ok(await addressService.ListAsync(query, cancellationToken));

    /// <summary>Thêm địa chỉ; địa chỉ đầu tiên tự thành mặc định.</summary>
    [HttpPost]
    [ProducesResponseType<AddressResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateAsync(AddressRequest request, CancellationToken cancellationToken)
    {
        var created = await addressService.CreateAsync(request, cancellationToken);
        // Chưa có endpoint GET theo id nên Location trỏ về danh sách kèm id để client tra cứu.
        return Created($"/api/v1/me/addresses/{created.Id}", created);
    }

    /// <summary>Sửa địa chỉ của tôi.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<AddressResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateAsync(Guid id, AddressRequest request, CancellationToken cancellationToken) =>
        Ok(await addressService.UpdateAsync(id, request, cancellationToken));

    /// <summary>Xóa địa chỉ; nếu là mặc định, địa chỉ mới nhất còn lại trở thành mặc định.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await addressService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Đặt địa chỉ này làm mặc định.</summary>
    [HttpPut("{id:guid}/default")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SetDefaultAsync(Guid id, CancellationToken cancellationToken)
    {
        await addressService.SetDefaultAsync(id, cancellationToken);
        return NoContent();
    }
}
