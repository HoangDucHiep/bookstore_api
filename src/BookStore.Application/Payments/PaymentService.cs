using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Orders;
using BookStore.Domain.Orders;

namespace BookStore.Application.Payments;

/// <summary>
/// Tạo Payment Attempt VNPay (PAY-1, PAY-6). Khóa Order trước nên hủy/hết hạn song song xếp hàng sau; số tiền và hạn lấy từ Order,
/// không từ client. Mỗi lần gọi thêm một PaymentTransaction với TxnRef mới.
/// </summary>
public class PaymentService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IVnPayService vnPay) : IPaymentService
{
    public async Task<CreateVnPayPaymentResponse> CreateVnPayPaymentAsync(
        CreateVnPayPaymentRequest request, string clientIp, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Chưa đăng nhập.");

        // Báo thiếu cấu hình trước khi giữ khóa hay ghi gì vào DB.
        if (!vnPay.IsConfigured)
            throw new ServiceUnavailableException("Thanh toán VNPay hiện chưa được cấu hình.");

        var now = clock.UtcNow;

        // Exception trước commit làm transaction bị dispose chưa commit = không để lại attempt mồ côi.
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);

        // Đơn của người khác hoặc không tồn tại đều là 404.
        var order = await db.LockOrderForUpdateAsync(request.OrderId, userId, cancellationToken);
        EnsurePayable(order, now);

        var expiresAt = order.ExpiresAt!.Value;
        var txnRef = TxnRefGenerator.Generate(order.OrderNumber, now);
        db.PaymentTransactions.Add(PaymentTransaction.CreateVnPayAttempt(order.Id, txnRef, order.Total, now));

        var paymentUrl = vnPay.BuildPaymentUrl(new VnPayPaymentUrlRequest(
            txnRef, order.Total, $"Thanh toan don hang {order.OrderNumber}", clientIp, now, expiresAt));

        await db.SaveChangesAsync(cancellationToken);
        // Không truyền token khi commit: hủy request đúng lúc này không được để lại trạng thái commit mập mờ.
        await transaction.CommitAsync(CancellationToken.None);

        return new CreateVnPayPaymentResponse(paymentUrl, txnRef, expiresAt);
    }

    private static void EnsurePayable(Order order, DateTime now)
    {
        if (order.PaymentMethod != PaymentMethod.VNPay)
            throw new BusinessRuleException("Đơn hàng này không thanh toán qua VNPay.");
        if (order.PaymentStatus == PaymentStatus.Paid)
            throw new ConflictException("Đơn hàng đã được thanh toán.");
        if (order.Status != OrderStatus.Pending)
            throw new BusinessRuleException($"Đơn hàng đang ở trạng thái {order.Status}, không thể thanh toán.");
        // Job hết hạn chạy mỗi phút nên có khoảng trễ: đơn quá hạn vẫn có thể còn Pending trong DB.
        if (order.ExpiresAt is null || order.ExpiresAt <= now)
            throw new BusinessRuleException("Đơn hàng đã hết hạn thanh toán.");
    }
}
