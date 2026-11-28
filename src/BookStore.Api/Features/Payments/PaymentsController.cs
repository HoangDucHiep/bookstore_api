using BookStore.Api.Security;
using BookStore.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Payments;

[ApiController]
[Authorize]
[Route("api/v1/payments")]
public class PaymentsController(IPaymentService paymentService) : ControllerBase
{
    /// <summary>
    /// Tạo một lần thanh toán VNPay (Payment Attempt) cho đơn VNPay của tôi và trả <c>paymentUrl</c> để chuyển khách sang VNPay.
    /// Số tiền và hạn thanh toán lấy từ đơn, không từ client; mỗi lần gọi sinh <c>txnRef</c> mới.
    /// 404 nếu đơn không phải của tôi; 409 nếu đã thanh toán; 422 nếu đơn không phải VNPay, không còn Pending hoặc đã hết hạn; 503 nếu VNPay chưa cấu hình.
    /// </summary>
    [HttpPost("vnpay/create")]
    [ProducesResponseType<CreateVnPayPaymentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> CreateVnPayAsync(CreateVnPayPaymentRequest request, CancellationToken cancellationToken) =>
        Ok(await paymentService.CreateVnPayPaymentAsync(request, ClientIp.Resolve(HttpContext), cancellationToken));
}
