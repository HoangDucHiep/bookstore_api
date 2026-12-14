using BookStore.Domain.Common;

namespace BookStore.Domain.Orders;

/// <summary>
/// Một Payment Attempt: một lần khách được chuyển sang cổng thanh toán cho một Order. Một Order có nhiều attempt,
/// mỗi attempt có <see cref="TxnRef"/> riêng (không bao giờ là OrderId trần) để cho phép thanh toán lại.
/// Các cột kết quả (mã phản hồi, RawData...) do IPN ghi sau; lúc tạo chỉ có số tiền chụp từ Order.
/// </summary>
public class PaymentTransaction
{
    public const string VnPayProvider = "VNPay";
    public const int TxnRefMaxLength = 100;

    private PaymentTransaction() { }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public string Provider { get; private set; } = "";
    public string TxnRef { get; private set; } = "";

    /// <summary>Số tiền VND (chưa nhân 100) chụp từ Order.Total lúc tạo attempt.</summary>
    public decimal Amount { get; private set; }

    public PaymentTransactionStatus Status { get; private set; }
    public string? ProviderTransactionNo { get; private set; }
    public string? ResponseCode { get; private set; }
    public string? BankCode { get; private set; }
    public DateTime? PayDate { get; private set; }

    /// <summary>Dữ liệu thô của callback (JSON) để debug; IPN ghi sau.</summary>
    public string? RawData { get; private set; }

    public DateTime CreatedAt { get; private set; }

    /// <summary>
    /// Attempt đã có kết quả từ IPN. Expired KHÔNG tính: job dọn dẹp chỉ đánh dấu attempt treo, chưa từng nhận kết quả,
    /// nên IPN thành công đến muộn vẫn phải được ghi nhận (ADR 0001) thay vì bị coi là đã xác nhận.
    /// </summary>
    public bool IsProcessed => Status is PaymentTransactionStatus.Succeeded or PaymentTransactionStatus.Failed;

    public static PaymentTransaction CreateVnPayAttempt(Guid orderId, string txnRef, decimal amount, DateTime now)
    {
        if (orderId == Guid.Empty)
            throw new DomainException("Đơn hàng không hợp lệ.");
        if (string.IsNullOrWhiteSpace(txnRef) || txnRef.Length > TxnRefMaxLength)
            throw new DomainException($"Mã giao dịch phải có từ 1 đến {TxnRefMaxLength} ký tự.");
        if (amount <= 0 || amount != decimal.Truncate(amount))
            throw new DomainException("Số tiền thanh toán phải là số đồng nguyên dương.");

        return new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            Provider = VnPayProvider,
            TxnRef = txnRef,
            Amount = amount,
            Status = PaymentTransactionStatus.Pending,
            CreatedAt = now,
        };
    }

    public const int ProviderTransactionNoMaxLength = 50;
    public const int ResponseCodeMaxLength = 10;
    public const int BankCodeMaxLength = 20;

    /// <summary>IPN báo thanh toán thành công (vnp_ResponseCode = 00 và vnp_TransactionStatus = 00). Chỉ attempt chưa có kết quả (Pending hoặc Expired) mới chuyển được.</summary>
    public void MarkSucceeded(string? providerTransactionNo, string responseCode, string? bankCode, DateTime? payDateUtc, string rawData) =>
        Complete(PaymentTransactionStatus.Succeeded, providerTransactionNo, responseCode, bankCode, payDateUtc, rawData);

    /// <summary>IPN báo thất bại (khách hủy, hết thời gian, không đủ tiền...). Order không bị ảnh hưởng: khách được thanh toán lại tới ExpiresAt.</summary>
    public void MarkFailed(string? providerTransactionNo, string responseCode, string? bankCode, DateTime? payDateUtc, string rawData) =>
        Complete(PaymentTransactionStatus.Failed, providerTransactionNo, responseCode, bankCode, payDateUtc, rawData);

    /// <summary>Lưu dữ liệu thô của một callback bị từ chối (vd sai số tiền) mà không đổi kết quả; attempt đã chốt thì giữ nguyên dữ liệu cũ.</summary>
    public void RecordRawData(string rawData)
    {
        if (!IsProcessed)
            RawData = rawData;
    }

    private void Complete(
        PaymentTransactionStatus result, string? providerTransactionNo, string responseCode, string? bankCode, DateTime? payDateUtc, string rawData)
    {
        if (IsProcessed)
            throw new DomainException($"Giao dịch đã được xử lý (trạng thái {Status}).");
        if (string.IsNullOrWhiteSpace(responseCode))
            throw new DomainException("Thiếu mã phản hồi của cổng thanh toán.");

        Status = result;
        ProviderTransactionNo = Cut(providerTransactionNo, ProviderTransactionNoMaxLength);
        ResponseCode = Cut(responseCode, ResponseCodeMaxLength);
        BankCode = Cut(bankCode, BankCodeMaxLength);
        PayDate = payDateUtc;
        RawData = rawData;
    }

    private static string? Cut(string? value, int max) =>
        string.IsNullOrEmpty(value) ? null : value.Length > max ? value[..max] : value;
}
