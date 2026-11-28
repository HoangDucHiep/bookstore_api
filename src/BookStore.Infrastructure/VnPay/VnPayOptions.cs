namespace BookStore.Infrastructure.VnPay;

/// <summary>
/// Cấu hình VNPay (VnPay__TmnCode, VnPay__HashSecret, VnPay__BaseUrl, VnPay__ReturnUrl, VnPay__IpnUrl).
/// Để trống cả bốn giá trị bắt buộc = chưa bật VNPay (app vẫn chạy, chức năng báo "chưa cấu hình"); điền một phần = lỗi khi khởi động.
/// </summary>
public class VnPayOptions
{
    public const string SectionName = "VnPay";

    /// <summary>Mã website (vnp_TmnCode) do VNPay cấp, tài liệu: 8 ký tự.</summary>
    public string TmnCode { get; set; } = "";

    /// <summary>Khóa ký HMAC-SHA512. Bí mật: không log, không trả ra API.</summary>
    public string HashSecret { get; set; } = "";

    /// <summary>URL cổng thanh toán (sandbox: https://sandbox.vnpayment.vn/paymentv2/vpcpay.html).</summary>
    public string BaseUrl { get; set; } = "";

    /// <summary>URL VNPay chuyển khách về sau khi thanh toán (chỉ để hiển thị kết quả).</summary>
    public string ReturnUrl { get; set; } = "";

    /// <summary>URL IPN đăng ký trên cổng quản trị VNPay; không nằm trong URL thanh toán, giữ ở đây để ticket IPN dùng.</summary>
    public string IpnUrl { get; set; } = "";

    /// <summary>vnp_Version theo tài liệu hiện hành.</summary>
    public string Version { get; set; } = "2.1.0";

    /// <summary>vnp_Locale: <c>vn</c> hoặc <c>en</c>.</summary>
    public string Locale { get; set; } = "vn";

    /// <summary>vnp_OrderType: mã danh mục hàng hóa của VNPay (ví dụ trong tài liệu: <c>other</c>).</summary>
    public string OrderType { get; set; } = "other";

    /// <summary>Đã điền đủ và hợp lệ các giá trị bắt buộc (xem <see cref="VnPayOptionsValidator"/>).</summary>
    public bool IsConfigured => VnPayOptionsValidator.Validate(this).Count == 0;

    /// <summary>Có điền ít nhất một giá trị bắt buộc (nghĩa là người vận hành định bật VNPay).</summary>
    public bool IsAnyRequiredValueSet =>
        !string.IsNullOrWhiteSpace(TmnCode) || !string.IsNullOrWhiteSpace(HashSecret)
        || !string.IsNullOrWhiteSpace(BaseUrl) || !string.IsNullOrWhiteSpace(ReturnUrl);

    // Không để HashSecret lọt vào log/exception khi ai đó in options.
    public override string ToString() =>
        $"VnPayOptions {{ TmnCode = {TmnCode}, HashSecret = {(string.IsNullOrEmpty(HashSecret) ? "(empty)" : "***")}, BaseUrl = {BaseUrl}, ReturnUrl = {ReturnUrl} }}";
}
