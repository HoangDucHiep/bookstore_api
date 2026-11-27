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
    // Dùng tên route thay vì CreatedAtAction vì MVC bỏ hậu tố Async khỏi tên action.
    private const string GetRouteName = "GetMyAddress";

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
        return CreatedAtRoute(GetRouteName, new { id = created.Id }, created);
    }

    /// <summary>Xem một địa chỉ của tôi; địa chỉ của người khác trả 404.</summary>
    [HttpGet("{id:guid}", Name = GetRouteName)]
    [ProducesResponseType<AddressResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Ok(await addressService.GetAsync(id, cancellationToken));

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
