using System.Text.Json.Serialization;

namespace BookStore.Application.Payments;

/// <summary>
/// Phản hồi IPN theo tài liệu VNPay (https://sandbox.vnpayment.vn/apis/docs/thanh-toan-pay/pay.html): JSON có đúng hai trường
/// <c>RspCode</c> và <c>Message</c>, viết hoa chữ đầu (nên gắn tên JSON tường minh, không theo camelCase mặc định của API).
/// 00 và 02 làm VNPay dừng gọi lại; 01, 04, 97, 99 (hoặc timeout) làm VNPay gọi lại tối đa 10 lần, cách nhau 5 phút.
/// </summary>
public sealed record VnPayIpnResult(
    [property: JsonPropertyName("RspCode")] string RspCode,
    [property: JsonPropertyName("Message")] string Message)
{
    public static readonly VnPayIpnResult Success = new("00", "Confirm Success");
    public static readonly VnPayIpnResult OrderNotFound = new("01", "Order not found");
    public static readonly VnPayIpnResult AlreadyConfirmed = new("02", "Order already confirmed");
    public static readonly VnPayIpnResult InvalidAmount = new("04", "invalid amount");
    public static readonly VnPayIpnResult InvalidSignature = new("97", "Invalid signature");
    public static readonly VnPayIpnResult UnknownError = new("99", "Unknow error");
}
