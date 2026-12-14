using BookStore.Application.Common.Exceptions;

namespace BookStore.Application.Payments;

/// <summary>ReturnUrl chỉ để hiển thị (PAY-2): verify chữ ký rồi diễn giải mã phản hồi, tuyệt đối không đụng DB.</summary>
public class VnPayReturnService(IVnPayService vnPay) : IVnPayReturnService
{
    // Bảng mã vnp_ResponseCode theo tài liệu VNPay.
    private static readonly Dictionary<string, string> Messages = new()
    {
        ["00"] = "Giao dịch thành công.",
        ["07"] = "Tiền đã bị trừ nhưng giao dịch bị nghi ngờ gian lận hoặc bất thường.",
        ["09"] = "Thẻ/tài khoản chưa đăng ký dịch vụ InternetBanking.",
        ["10"] = "Xác thực thông tin thẻ/tài khoản sai quá 3 lần.",
        ["11"] = "Đã hết thời gian chờ thanh toán.",
        ["12"] = "Thẻ/tài khoản bị khóa.",
        ["13"] = "Nhập sai mật khẩu xác thực giao dịch (OTP).",
        ["24"] = "Khách hàng đã hủy giao dịch.",
        ["51"] = "Tài khoản không đủ số dư.",
        ["65"] = "Tài khoản đã vượt hạn mức giao dịch trong ngày.",
        ["75"] = "Ngân hàng thanh toán đang bảo trì.",
        ["79"] = "Nhập sai mật khẩu thanh toán quá số lần quy định.",
        ["99"] = "Lỗi khác.",
    };

    public VnPayReturnResponse Handle(IReadOnlyList<KeyValuePair<string, string?>> query)
    {
        if (!vnPay.IsConfigured)
            throw new ServiceUnavailableException("Thanh toán VNPay hiện chưa được cấu hình.");

        if (!vnPay.VerifySignature(query))
            return new VnPayReturnResponse(false, false, null, null, null, "Chữ ký không hợp lệ.");

        var callback = VnPayCallback.TryParse(query);
        if (callback is null)
            return new VnPayReturnResponse(false, false, null, null, null, "Dữ liệu trả về từ VNPay không đầy đủ.");

        var message = callback.IsSuccess
            ? Messages["00"]
            : Messages.GetValueOrDefault(callback.ResponseCode, "Giao dịch không thành công.");
        return new VnPayReturnResponse(true, callback.IsSuccess, callback.TxnRef, callback.Amount / 100m, callback.ResponseCode, message);
    }
}
