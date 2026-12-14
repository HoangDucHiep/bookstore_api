using BookStore.Application.Carts;
using BookStore.Application.Coupons;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Coupons;

[ApiController]
[Authorize]
[Route("api/v1/coupons")]
public class CouponsController(ICartService cartService) : ControllerBase
{
    /// <summary>
    /// Kiểm tra coupon trên subtotal giỏ hàng hiện tại (chỉ item hợp lệ, tính ở server); trả giảm dự kiến hoặc lý do (Reason) không dùng được.
    /// Chỉ xem trước, không tiêu thụ lượt dùng.
    /// Giới hạn 10 lượt/phút/user (dùng chung với xem giỏ kèm couponCode).
    /// </summary>
    [ServiceFilter<CouponLookupRateLimitFilter>]
    [HttpPost("validate")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<CouponPreviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ValidateAsync(ValidateCouponRequest request, CancellationToken cancellationToken)
    {
        var cart = await cartService.GetWithCouponAsync(request.Code, cancellationToken);
        return Ok(cart.CouponPreview);
    }
}
