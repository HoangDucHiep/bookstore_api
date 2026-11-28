using BookStore.Domain.Orders;

namespace BookStore.Application.Orders;

/// <summary>Tham số phân trang và lọc trạng thái cho lịch sử đơn hàng của khách.</summary>
public record OrderListQuery(int Page = 1, int PageSize = 20, OrderStatus? Status = null);
