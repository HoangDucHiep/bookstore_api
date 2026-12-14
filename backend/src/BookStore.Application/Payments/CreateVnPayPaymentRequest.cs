namespace BookStore.Application.Payments;

/// <summary>Chỉ nhận id đơn. Số tiền, hạn thanh toán và mã giao dịch luôn do server lấy từ Order; trường khác client gửi lên bị bỏ qua.</summary>
public record CreateVnPayPaymentRequest(Guid OrderId);
