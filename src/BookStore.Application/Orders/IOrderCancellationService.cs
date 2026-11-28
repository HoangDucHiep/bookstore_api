namespace BookStore.Application.Orders;

public interface IOrderCancellationService
{
    /// <summary>Customer hủy đơn của chính mình (VNPay Pending hoặc COD Processing); đơn của người khác là NotFound.</summary>
    Task<OrderResponse> CancelMyOrderAsync(Guid orderId, CancelOrderRequest? request, CancellationToken cancellationToken);

    /// <summary>Admin hủy mọi đơn Pending/Processing; đơn đã Paid chuyển PaymentStatus sang Refunded (hoàn tiền thủ công).</summary>
    Task<OrderResponse> CancelAsAdminAsync(Guid orderId, CancelOrderRequest? request, CancellationToken cancellationToken);
}
