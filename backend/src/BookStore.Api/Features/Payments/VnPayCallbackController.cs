using BookStore.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Payments;

/// <summary>Hai điểm VNPay gọi tới: IPN (server-to-server) và ReturnUrl (trình duyệt khách). Cả hai ẩn danh, tin vào chữ ký.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/v1/payments/vnpay")]
public class VnPayCallbackController(IVnPayIpnService ipnService, IVnPayReturnService returnService) : ControllerBase
{
    /// <summary>
    /// IPN của VNPay (GET theo tài liệu): nguồn sự thật duy nhất đổi trạng thái thanh toán và đơn. Luôn trả HTTP 200 kèm
    /// <c>{"RspCode","Message"}</c>: 00 thành công, 01 không thấy giao dịch, 02 đã xác nhận trước đó, 04 sai số tiền, 97 sai chữ ký, 99 lỗi khác.
    /// </summary>
    [HttpGet("ipn")]
    [ProducesResponseType<VnPayIpnResult>(StatusCodes.Status200OK)]
    public async Task<IActionResult> IpnAsync(CancellationToken cancellationToken) =>
        Ok(await ipnService.HandleAsync(ReadQuery(), cancellationToken));

    /// <summary>
    /// ReturnUrl: khách quay về từ VNPay. Chỉ verify chữ ký và trả kết quả để hiển thị, KHÔNG đổi trạng thái đơn hay thanh toán
    /// (chỉ IPN làm việc đó); đọc lại đơn qua API đơn hàng để biết trạng thái cuối cùng. 503 nếu VNPay chưa cấu hình.
    /// </summary>
    [HttpGet("return")]
    [ProducesResponseType<VnPayReturnResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public IActionResult Return() => Ok(returnService.Handle(ReadQuery()));

    // Giữ cả tham số trùng tên (mỗi giá trị một cặp) để thư viện chữ ký từ chối chúng.
    private List<KeyValuePair<string, string?>> ReadQuery() =>
        Request.Query
            .SelectMany(q => q.Value.Select(v => KeyValuePair.Create(q.Key, v)))
            .ToList();
}
