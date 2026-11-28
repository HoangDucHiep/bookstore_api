using BookStore.Application.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BookStore.Api.Features.Orders;

[ApiController]
[Authorize]
[Route("api/v1/orders")]
public class OrderCancellationController(IOrderCancellationService cancellationService) : ControllerBase
{
    /// <summary>
    /// Hủy đơn của tôi (đơn VNPay chưa thanh toán hoặc đơn COD đang xử lý); hoàn kho và coupon. Body là tùy chọn.
    /// 404 nếu đơn không phải của tôi; 422 nếu đơn không còn hủy được (đang giao, đã hoàn tất, đã hủy...).
    /// </summary>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CancelAsync(
        Guid id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CancelOrderRequest? request,
        CancellationToken cancellationToken) =>
        Ok(await cancellationService.CancelMyOrderAsync(id, request, cancellationToken));
}
