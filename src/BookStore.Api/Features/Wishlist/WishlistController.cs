using BookStore.Application.Carts;
using BookStore.Application.Common.Models;
using BookStore.Application.Wishlist;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Wishlist;

[ApiController]
[Authorize]
[Route("api/v1/wishlist")]
public class WishlistController(IWishlistService wishlistService) : ControllerBase
{
    /// <summary>Xem wishlist của tôi (phân trang, mới thêm trước); sách đã xóa/ngừng bán vẫn hiện kèm cờ trạng thái.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<WishlistItemResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ListAsync([FromQuery] WishlistListQuery query, CancellationToken cancellationToken) =>
        Ok(await wishlistService.ListAsync(query, cancellationToken));

    /// <summary>Thêm sách vào wishlist; thêm trùng vẫn thành công (idempotent).</summary>
    [HttpPost("items")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddItemAsync(AddWishlistItemRequest request, CancellationToken cancellationToken)
    {
        await wishlistService.AddItemAsync(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Xóa sách khỏi wishlist; sách không có trong wishlist vẫn trả 204 (idempotent).</summary>
    [HttpDelete("items/{bookId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RemoveItemAsync(Guid bookId, CancellationToken cancellationToken)
    {
        await wishlistService.RemoveItemAsync(bookId, cancellationToken);
        return NoContent();
    }

    /// <summary>Chuyển một sách từ wishlist sang giỏ hàng theo quy tắc của giỏ (tồn kho, ngừng bán, đã xóa); body {quantity} tùy chọn, mặc định 1.</summary>
    [HttpPost("items/{bookId:guid}/move-to-cart")]
    [ProducesResponseType<CartResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> MoveToCartAsync(
        Guid bookId, MoveToCartRequest? request, CancellationToken cancellationToken) =>
        Ok(await wishlistService.MoveToCartAsync(bookId, request ?? new MoveToCartRequest(), cancellationToken));
}
