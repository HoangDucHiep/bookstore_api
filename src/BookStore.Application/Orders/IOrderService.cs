namespace BookStore.Application.Orders;

public interface IOrderService
{
    /// <summary>Đơn của chính người gọi; đơn của người khác hoặc không tồn tại đều là NotFound.</summary>
    Task<OrderResponse> GetAsync(Guid id, CancellationToken cancellationToken);
}
