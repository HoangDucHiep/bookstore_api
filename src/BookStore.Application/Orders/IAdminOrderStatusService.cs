namespace BookStore.Application.Orders;

public interface IAdminOrderStatusService
{
    /// <summary>Chuyển đơn sang trạng thái admin yêu cầu; state machine của <c>Order</c> quyết định bước đó có hợp lệ không.</summary>
    Task<OrderResponse> UpdateStatusAsync(Guid orderId, UpdateOrderStatusRequest request, CancellationToken cancellationToken);
}
