using System.Globalization;
using System.Security.Cryptography;

namespace BookStore.Application.Payments;

/// <summary>
/// Sinh <c>vnp_TxnRef</c> cho mỗi Payment Attempt: mã đơn (bỏ ký tự không phải chữ/số vì VNPay quy định Alphanumeric)
/// + thời điểm tạo theo giờ VN + 16 ký tự hex ngẫu nhiên (8 byte). Phần ngẫu nhiên giữ các lần bấm thanh toán trong cùng một giây vẫn khác nhau;
/// chốt chặn cuối là unique index trên TxnRef.
/// </summary>
public static class TxnRefGenerator
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    public static string Generate(string orderNumber, DateTime utcNow)
    {
        var compactNumber = new string(orderNumber.Where(char.IsAsciiLetterOrDigit).ToArray());
        var stamp = utcNow.Add(VietnamOffset).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        return compactNumber + stamp + RandomNumberGenerator.GetHexString(16);
    }
}
