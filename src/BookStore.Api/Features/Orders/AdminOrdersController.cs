using BookStore.Application.Common.Models;
using BookStore.Application.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Orders;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/admin/orders")]
public class AdminOrdersController(IAdminOrderService adminOrderService) : ControllerBase
{
    /// <summary>Danh sách tất cả đơn hàng cho Admin (phân trang, mới nhất trước, lọc trạng thái và tìm chính xác theo mã đơn).</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<AdminOrderListItemResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListAsync([FromQuery] AdminOrderListQuery query, CancellationToken cancellationToken) =>
        Ok(await adminOrderService.ListAsync(query, cancellationToken));

    /// <summary>Xem chi tiết một đơn hàng cho Admin gồm snapshot sản phẩm, địa chỉ giao hàng, thông tin thanh toán, coupon và khách hàng.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<AdminOrderDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Ok(await adminOrderService.GetAsync(id, cancellationToken));
}
