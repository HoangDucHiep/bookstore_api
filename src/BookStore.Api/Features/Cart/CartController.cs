using BookStore.Api.Features.Coupons;
using BookStore.Application.Carts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Cart;

[ApiController]
[Authorize]
[Route("api/v1/cart")]
public class CartController(ICartService cartService) : ControllerBase
{
    /// <summary>Xem giỏ hàng hiện tại của tôi; item ngừng bán, đã xóa hoặc vượt tồn kho bị đánh dấu không hợp lệ và loại khỏi tạm tính. Truyền couponCode (không phân biệt hoa thường) để xem trước giảm giá trên subtotal đó, chưa dùng coupon.</summary>
    [ServiceFilter<CouponLookupRateLimitFilter>]
    [HttpGet]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<CartResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAsync([FromQuery] string? couponCode, CancellationToken cancellationToken) =>
        Ok(await cartService.GetWithCouponAsync(couponCode, cancellationToken));

    /// <summary>Thêm sách vào giỏ hàng (nếu đã có thì cộng dồn số lượng); từ chối nếu vượt tồn kho hoặc sách ngừng bán/đã xóa.</summary>
    [HttpPost("items")]
    [ProducesResponseType<CartResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> AddItemAsync(AddCartItemRequest request, CancellationToken cancellationToken) =>
        Ok(await cartService.AddItemAsync(request, cancellationToken));

    /// <summary>Cập nhật số lượng một sách trong giỏ hàng; từ chối nếu vượt tồn kho hoặc sách ngừng bán/đã xóa.</summary>
    [HttpPut("items/{bookId:guid}")]
    [ProducesResponseType<CartResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateItemAsync(
        Guid bookId, UpdateCartItemRequest request, CancellationToken cancellationToken) =>
        Ok(await cartService.UpdateItemQuantityAsync(bookId, request, cancellationToken));

    /// <summary>Xóa một sách khỏi giỏ hàng.</summary>
    [HttpDelete("items/{bookId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveItemAsync(Guid bookId, CancellationToken cancellationToken)
    {
        await cartService.RemoveItemAsync(bookId, cancellationToken);
        return NoContent();
    }

    /// <summary>Xóa toàn bộ sách trong giỏ hàng.</summary>
    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ClearAsync(CancellationToken cancellationToken)
    {
        await cartService.ClearAsync(cancellationToken);
        return NoContent();
    }
}
