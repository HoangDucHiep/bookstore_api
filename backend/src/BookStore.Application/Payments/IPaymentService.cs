namespace BookStore.Application.Payments;

public interface IPaymentService
{
    /// <summary>Tạo một Payment Attempt mới cho đơn VNPay của tôi và trả URL thanh toán.</summary>
    Task<CreateVnPayPaymentResponse> CreateVnPayPaymentAsync(
        CreateVnPayPaymentRequest request, string clientIp, CancellationToken cancellationToken);
}
