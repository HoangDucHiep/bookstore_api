namespace BookStore.Application.Payments;

/// <summary>
/// Dữ liệu để dựng URL thanh toán VNPay. Mọi giá trị do server lấy từ Order; thời gian là UTC (thư viện tự đổi sang giờ Việt Nam).
/// <paramref name="Amount"/> là VND nguyên, chưa nhân 100.
/// </summary>
public record VnPayPaymentUrlRequest(
    string TxnRef,
    decimal Amount,
    string OrderInfo,
    string IpAddress,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc);
