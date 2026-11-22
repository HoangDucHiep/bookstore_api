using BookStore.Application.Locations;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Locations;

[ApiController]
[Route("api/v1/provinces")]
public class ProvincesController(ILocationService locationService) : ControllerBase
{
    /// <summary>Danh sách 34 tỉnh/thành phố (sắp xếp theo tên, không phân trang vì là dữ liệu tham chiếu nhỏ).</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<LocationResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListAsync(CancellationToken cancellationToken) =>
        Ok(await locationService.ListProvincesAsync(cancellationToken));

    /// <summary>Danh sách phường/xã của một tỉnh/thành (sắp xếp theo tên, không phân trang).</summary>
    [HttpGet("{code}/wards")]
    [ProducesResponseType<IReadOnlyList<LocationResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListWardsAsync(string code, CancellationToken cancellationToken) =>
        Ok(await locationService.ListWardsAsync(code, cancellationToken));
}
