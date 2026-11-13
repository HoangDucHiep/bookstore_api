using System.Globalization;
using System.Text.Json;

namespace BookStore.Application.Payments;

/// <summary>
/// Các trường cần dùng của một callback VNPay (IPN hoặc ReturnUrl), đọc từ query đã được verify chữ ký.
/// <see cref="Amount"/> là số nguyên VNPay gửi (VND × 100), chưa chia.
/// </summary>
public sealed record VnPayCallback(
    string TxnRef,
    long Amount,
    string ResponseCode,
    string? TransactionStatus,
    string? TransactionNo,
    string? BankCode,
    DateTime? PayDateUtc)
{
    public const string SuccessCode = "00";
    private const int TxnRefMaxLength = 100;
    private const string PayDateFormat = "yyyyMMddHHmmss";
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    /// <summary>Thành công khi mã phản hồi là 00 và (nếu có) trạng thái giao dịch tại VNPay cũng là 00.</summary>
    public bool IsSuccess => ResponseCode == SuccessCode && (TransactionStatus is null || TransactionStatus == SuccessCode);

    /// <summary>Null khi thiếu hoặc sai định dạng vnp_TxnRef, vnp_Amount (số nguyên dương), vnp_ResponseCode.</summary>
    public static VnPayCallback? TryParse(IEnumerable<KeyValuePair<string, string?>> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in query)
            values.TryAdd(key, value ?? "");

        string? Get(string key) => values.TryGetValue(key, out var v) && v.Length > 0 ? v : null;

        var txnRef = Get("vnp_TxnRef");
        var response = Get("vnp_ResponseCode");
        var amountText = Get("vnp_Amount");
        if (txnRef is null or { Length: > TxnRefMaxLength } || response is null || amountText is null)
            return null;
        if (!long.TryParse(amountText, NumberStyles.None, CultureInfo.InvariantCulture, out var amount) || amount <= 0)
            return null;

        return new VnPayCallback(
            txnRef, amount, response, Get("vnp_TransactionStatus"), Get("vnp_TransactionNo"), Get("vnp_BankCode"),
            ParsePayDate(Get("vnp_PayDate")));
    }

    /// <summary>JSON của mọi tham số vnp_* trừ chữ ký, để lưu vào PaymentTransaction.RawData (không lưu chữ ký đầy đủ).</summary>
    public static string ToRawJson(IEnumerable<KeyValuePair<string, string?>> query)
    {
        var values = new SortedDictionary<string, string?>(StringComparer.Ordinal);
        foreach (var (key, value) in query)
        {
            if (key.StartsWith("vnp_", StringComparison.Ordinal) && key is not ("vnp_SecureHash" or "vnp_SecureHashType"))
                values.TryAdd(key, value);
        }
        return JsonSerializer.Serialize(values);
    }

    // vnp_PayDate theo giờ Việt Nam (UTC+7, không có giờ mùa hè); sai định dạng thì bỏ qua thay vì làm hỏng việc ghi nhận tiền.
    private static DateTime? ParsePayDate(string? value)
    {
        if (!DateTime.TryParseExact(value, PayDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            return null;
        return DateTime.SpecifyKind(local - VietnamOffset, DateTimeKind.Utc);
    }
}
