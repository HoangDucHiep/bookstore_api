using BookStore.Application.Common.Models;

namespace BookStore.Application.Orders;

/// <summary>Dịch vụ xem và tìm kiếm đơn hàng cho Admin (chỉ đọc).</summary>
public interface IAdminOrderService
{
    Task<PagedResult<AdminOrderListItemResponse>> ListAsync(AdminOrderListQuery query, CancellationToken cancellationToken);
    Task<AdminOrderDetailResponse> GetAsync(Guid id, CancellationToken cancellationToken);
}
