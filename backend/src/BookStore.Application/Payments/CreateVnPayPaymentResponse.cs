namespace BookStore.Application.Payments;

/// <summary>URL chuyển khách sang VNPay, mã giao dịch của attempt này và hạn thanh toán (= Order.ExpiresAt, UTC).</summary>
public record CreateVnPayPaymentResponse(string PaymentUrl, string TxnRef, DateTime ExpiresAt);
