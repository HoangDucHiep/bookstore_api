using BookStore.Application.Common.Models;
using BookStore.Application.Coupons;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Coupons;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/admin/coupons")]
public class AdminCouponsController(ICouponService couponService) : ControllerBase
{
    private const string GetRouteName = "GetAdminCoupon";

    /// <summary>Danh sách coupon cho Admin (phân trang, tìm theo mã).</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<CouponResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListAsync([FromQuery] CouponListQuery query, CancellationToken cancellationToken) =>
        Ok(await couponService.ListAsync(query, cancellationToken));

    /// <summary>Xem chi tiết một coupon.</summary>
    [HttpGet("{id:guid}", Name = GetRouteName)]
    [ProducesResponseType<CouponResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Ok(await couponService.GetAsync(id, cancellationToken));

    /// <summary>Tạo coupon; mã được chuẩn hóa (trim + chữ hoa) và phải duy nhất (409 nếu trùng).</summary>
    [HttpPost]
    [ProducesResponseType<CouponResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateAsync(CouponRequest request, CancellationToken cancellationToken)
    {
        var created = await couponService.CreateAsync(request, cancellationToken);
        return CreatedAtRoute(GetRouteName, new { id = created.Id }, created);
    }

    /// <summary>Cập nhật coupon; coupon đã có lượt dùng không đổi được mã hoặc loại (409).</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<CouponResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateAsync(Guid id, CouponRequest request, CancellationToken cancellationToken) =>
        Ok(await couponService.UpdateAsync(id, request, cancellationToken));

    /// <summary>Xóa mềm coupon (lịch sử sử dụng được giữ nguyên, mã không còn dùng được).</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await couponService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
