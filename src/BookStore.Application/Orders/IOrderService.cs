using BookStore.Application.Common.Models;

namespace BookStore.Application.Orders;

public interface IOrderService
{
    /// <summary>Danh sách đơn của chính người gọi, mới nhất lên đầu, phân trang và lọc theo trạng thái.</summary>
    Task<PagedResult<OrderListItemResponse>> ListAsync(OrderListQuery query, CancellationToken cancellationToken);

    /// <summary>Đơn của chính người gọi; đơn của người khác hoặc không tồn tại đều là NotFound.</summary>
    Task<OrderResponse> GetAsync(Guid id, CancellationToken cancellationToken);
}
