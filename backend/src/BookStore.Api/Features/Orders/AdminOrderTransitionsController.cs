using BookStore.Application.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Orders;

/// <summary>Admin chuyển trạng thái đơn; danh sách/xem đơn thuộc controller khác.</summary>
[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/admin/orders")]
public class AdminOrderTransitionsController(IAdminOrderStatusService statusService) : ControllerBase
{
    /// <summary>
    /// Chuyển đơn theo state machine: Processing → Shipping, Shipping → Completed (tăng SoldCount, đơn COD thành Paid),
    /// hoặc hủy đơn Pending/Processing (hoàn kho và coupon; đơn đã Paid thành Refunded, hoàn tiền thủ công).
    /// <c>reason</c> chỉ dùng khi status = Cancelled. Bước chuyển sai trả 422.
    /// </summary>
    [HttpPut("{id:guid}/status")]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateStatusAsync(Guid id, UpdateOrderStatusRequest request, CancellationToken cancellationToken) =>
        Ok(await statusService.UpdateStatusAsync(id, request, cancellationToken));
}
