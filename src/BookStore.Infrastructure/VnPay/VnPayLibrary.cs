using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BookStore.Application.Payments;

namespace BookStore.Infrastructure.VnPay;

/// <summary>
/// Dựng URL thanh toán VNPay và xác thực chữ ký. Thuần túy: không I/O, không đồng hồ, không HttpContext; mọi thời điểm
/// và IP đi vào qua tham số nên test được bằng dữ liệu cố định.
///
/// Quy tắc (https://sandbox.vnpayment.vn/apis/docs/thanh-toan-pay/pay.html):
/// tham số vnp_* sắp tăng dần theo tên (ordinal), mỗi cặp là <c>tên=giá trị đã URL-encode</c> nối bằng '&amp;';
/// chữ ký = HMAC-SHA512(HashSecret, chuỗi đó) dạng hex; vnp_SecureHash được nối vào cuối URL (không tham gia ký).
/// </summary>
public sealed class VnPayLibrary(VnPayOptions options)
{
    public const string SecureHashKey = "vnp_SecureHash";
    public const string SecureHashTypeKey = "vnp_SecureHashType";
    private const string ParamPrefix = "vnp_";
    private const string DateFormat = "yyyyMMddHHmmss";
    private const int OrderInfoMaxLength = 255;
    private const int TxnRefMaxLength = 100;
    private const int IpMinLength = 7;
    private const int IpMaxLength = 45;
    private const int AmountMaxDigits = 12;

    // Việt Nam không có giờ mùa hè nên UTC+7 cố định, không phụ thuộc dữ liệu time zone của hệ điều hành.
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    public string CreatePaymentUrl(VnPayPaymentUrlRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateRequest(request);

        var parameters = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_Version"] = options.Version,
            ["vnp_Command"] = "pay",
            ["vnp_TmnCode"] = options.TmnCode,
            ["vnp_Amount"] = ToVnPayAmount(request.Amount),
            ["vnp_CreateDate"] = FormatVietnamTime(request.CreatedAtUtc),
            ["vnp_CurrCode"] = "VND",
            ["vnp_IpAddr"] = request.IpAddress,
            ["vnp_Locale"] = options.Locale,
            ["vnp_OrderInfo"] = SanitizeOrderInfo(request.OrderInfo),
            ["vnp_OrderType"] = options.OrderType,
            ["vnp_ReturnUrl"] = options.ReturnUrl,
            ["vnp_ExpireDate"] = FormatVietnamTime(request.ExpiresAtUtc),
            ["vnp_TxnRef"] = request.TxnRef,
        };

        var signData = BuildSignData(parameters);
        return $"{options.BaseUrl}?{signData}&{SecureHashKey}={Sign(signData)}";
    }

    /// <summary>
    /// Kiểm tra chữ ký của dữ liệu VNPay gửi về (return/IPN): bỏ vnp_SecureHash và vnp_SecureHashType, ký lại phần vnp_* còn lại
    /// và so sánh thời gian hằng số. Thiếu chữ ký, tham số trùng tên hoặc chữ ký sai đều trả false.
    /// </summary>
    public bool VerifySignature(IEnumerable<KeyValuePair<string, string?>> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);

        string? receivedHash = null;
        var signed = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in parameters)
        {
            if (!key.StartsWith(ParamPrefix, StringComparison.Ordinal))
                continue;
            if (key == SecureHashKey)
            {
                if (receivedHash is not null)
                    return false;
                receivedHash = value ?? "";
                continue;
            }
            if (key == SecureHashTypeKey)
                continue;
            if (!signed.TryAdd(key, value ?? ""))
                return false;
        }

        if (string.IsNullOrEmpty(receivedHash))
            return false;

        var actual = Encoding.UTF8.GetBytes(receivedHash.ToLowerInvariant());
        if (Matches(signed, actual))
            return true;

        // Các mẫu của VNPay khác nhau ở tham số rỗng (PHP ký "key=", Java/.NET bỏ qua) nên thử thêm cách bỏ tham số rỗng.
        // Cả hai đều cần HashSecret nên không làm yếu việc xác thực.
        if (!signed.Values.Any(v => v.Length == 0))
            return false;
        var withoutEmpty = new SortedDictionary<string, string>(
            signed.Where(p => p.Value.Length > 0).ToDictionary(p => p.Key, p => p.Value), StringComparer.Ordinal);
        return Matches(withoutEmpty, actual);
    }

    private bool Matches(SortedDictionary<string, string> sorted, byte[] receivedLowerHex) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Sign(BuildSignData(sorted))), receivedLowerHex);

    /// <summary>Đọc ngày giờ VNPay (yyyyMMddHHmmss, giờ Việt Nam) về UTC; sai định dạng hoặc rỗng thì trả null.</summary>
    public static DateTime? TryParseVietnamTime(string? value)
    {
        if (!DateTime.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            return null;
        return DateTime.SpecifyKind(local - VietnamOffset, DateTimeKind.Utc);
    }

    /// <summary>VND nguyên × 100, dạng số nguyên không dấu phân cách (tài liệu: Numeric, tối đa 12 chữ số). Không dùng số thực.</summary>
    public static string ToVnPayAmount(decimal amountVnd)
    {
        if (amountVnd <= 0 || amountVnd != decimal.Truncate(amountVnd))
            throw new ArgumentOutOfRangeException(nameof(amountVnd), "Số tiền phải là số đồng nguyên dương.");
        var text = checked(amountVnd * 100m).ToString("0", CultureInfo.InvariantCulture);
        if (text.Length > AmountMaxDigits)
            throw new ArgumentOutOfRangeException(nameof(amountVnd), "Số tiền vượt giới hạn 12 chữ số của VNPay.");
        return text;
    }

    /// <summary>Đổi một thời điểm UTC sang chuỗi yyyyMMddHHmmss theo giờ Việt Nam (GMT+7).</summary>
    public static string FormatVietnamTime(DateTime utc)
    {
        // Kind=Local được quy về UTC; Unspecified coi là UTC vì toàn hệ thống lưu UTC.
        var normalized = utc.Kind == DateTimeKind.Local ? utc.ToUniversalTime() : utc;
        return normalized.Add(VietnamOffset).ToString(DateFormat, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// vnp_OrderInfo: tiếng Việt không dấu và không ký tự đặc biệt (tài liệu). Bỏ dấu, đổi đ/Đ, thay mọi ký tự ngoài chữ-số-khoảng trắng
    /// bằng khoảng trắng rồi gộp khoảng trắng.
    /// </summary>
    public static string SanitizeOrderInfo(string orderInfo)
    {
        ArgumentNullException.ThrowIfNull(orderInfo);
        var decomposed = orderInfo.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;
            builder.Append(char.IsAsciiLetterOrDigit(c) ? c : ' ');
        }

        var cleaned = string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return cleaned.Length > OrderInfoMaxLength ? cleaned[..OrderInfoMaxLength].TrimEnd() : cleaned;
    }

    /// <summary>
    /// URL-encode theo kiểu các mẫu PHP/Java của VNPay: giữ A-Z a-z 0-9 '-' '_' '.', khoảng trắng thành '+', còn lại %XX (hoa) trên UTF-8.
    /// Tự cài thay cho WebUtility để không phụ thuộc tập ký tự "an toàn" riêng của từng runtime.
    /// </summary>
    public static string Encode(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var b in Encoding.UTF8.GetBytes(value))
        {
            var c = (char)b;
            if (char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')
                builder.Append(c);
            else if (c == ' ')
                builder.Append('+');
            else
                builder.Append('%').Append(b.ToString("X2", CultureInfo.InvariantCulture));
        }
        return builder.ToString();
    }

    private static string BuildSignData(SortedDictionary<string, string> sortedParameters) =>
        string.Join('&', sortedParameters.Select(p => $"{Encode(p.Key)}={Encode(p.Value)}"));

    private string Sign(string data)
    {
        var hash = HMACSHA512.HashData(Encoding.UTF8.GetBytes(options.HashSecret), Encoding.UTF8.GetBytes(data));
        return Convert.ToHexStringLower(hash);
    }

    private static void ValidateRequest(VnPayPaymentUrlRequest request)
    {
        if (request.TxnRef is not { Length: > 0 and <= TxnRefMaxLength } || !request.TxnRef.All(char.IsAsciiLetterOrDigit))
            throw new ArgumentException($"vnp_TxnRef phải là chữ/số, dài 1-{TxnRefMaxLength} ký tự.", nameof(request));
        if (request.IpAddress is not { Length: >= IpMinLength and <= IpMaxLength })
            throw new ArgumentException($"vnp_IpAddr phải dài {IpMinLength}-{IpMaxLength} ký tự.", nameof(request));
        if (request.ExpiresAtUtc <= request.CreatedAtUtc)
            throw new ArgumentException("vnp_ExpireDate phải sau vnp_CreateDate.", nameof(request));
        if (SanitizeOrderInfo(request.OrderInfo).Length == 0)
            throw new ArgumentException("vnp_OrderInfo không được rỗng sau khi bỏ dấu/ký tự đặc biệt.", nameof(request));
    }
}
