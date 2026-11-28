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
}
