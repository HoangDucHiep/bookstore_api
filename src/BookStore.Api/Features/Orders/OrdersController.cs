using BookStore.Application.Common.Models;
using BookStore.Application.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Orders;

[ApiController]
[Authorize]
[Route("api/v1/orders")]
public class OrdersController(ICheckoutService checkoutService, IOrderService orderService) : ControllerBase
{
    // Dùng tên route thay vì CreatedAtAction vì MVC bỏ hậu tố Async khỏi tên action.
    private const string GetRouteName = "GetMyOrder";

    /// <summary>Danh sách đơn hàng của tôi (mới nhất lên đầu, phân trang mặc định 20/tối đa 100, lọc tùy chọn theo trạng thái).</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<OrderListItemResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ListAsync([FromQuery] OrderListQuery query, CancellationToken cancellationToken) =>
        Ok(await orderService.ListAsync(query, cancellationToken));

    /// <summary>
    /// Checkout toàn bộ giỏ hàng thành một đơn COD (Processing, chưa thanh toán). Giá, tổng tiền và tồn kho do server tính và trừ trong một transaction.
    /// 409 nếu giỏ có item ngừng bán/đã xóa/vượt tồn kho (body liệt kê trong <c>invalidItems</c>); 422 nếu giỏ trống, coupon không còn hợp lệ (<c>couponReason</c>) hoặc phương thức thanh toán chưa hỗ trợ.
    /// </summary>
    [HttpPost("checkout")]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken)
    {
        var order = await checkoutService.CheckoutAsync(request, cancellationToken);
        return CreatedAtRoute(GetRouteName, new { id = order.Id }, order);
    }

    /// <summary>Xem một đơn của tôi; đơn của người khác trả 404.</summary>
    [HttpGet("{id:guid}", Name = GetRouteName)]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Ok(await orderService.GetAsync(id, cancellationToken));
}
