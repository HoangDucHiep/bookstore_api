using BookStore.Application.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BookStore.Api.Features.Orders;

/// <summary>Các hành động chuyển trạng thái đơn của Admin; danh sách/xem đơn thuộc controller khác.</summary>
[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/admin/orders")]
public class AdminOrderTransitionsController(
    IOrderFulfillmentService fulfillmentService, IOrderCancellationService cancellationService) : ControllerBase
{
    /// <summary>Chuyển đơn Processing sang Shipping. Trạng thái khác trả 422.</summary>
    [HttpPost("{id:guid}/ship")]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ShipAsync(Guid id, CancellationToken cancellationToken) =>
        Ok(await fulfillmentService.ShipAsync(id, cancellationToken));

    /// <summary>Hoàn tất đơn Shipping: tăng SoldCount, đơn COD thành Paid. Trạng thái khác (kể cả đã Completed) trả 422.</summary>
    [HttpPost("{id:guid}/complete")]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CompleteAsync(Guid id, CancellationToken cancellationToken) =>
        Ok(await fulfillmentService.CompleteAsync(id, cancellationToken));

    /// <summary>
    /// Hủy đơn Pending/Processing; hoàn kho và coupon. Đơn đã Paid chuyển PaymentStatus sang Refunded (hoàn tiền thủ công, không gọi cổng thanh toán). Body là tùy chọn.
    /// </summary>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CancelAsync(
        Guid id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CancelOrderRequest? request,
        CancellationToken cancellationToken) =>
        Ok(await cancellationService.CancelAsAdminAsync(id, request, cancellationToken));
}
