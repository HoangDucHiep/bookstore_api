using BookStore.Domain.Orders;

namespace BookStore.Application.Orders;

/// <summary>Tham số lọc, tìm theo mã đơn và phân trang danh sách đơn hàng cho Admin.</summary>
public record AdminOrderListQuery(
    int Page = 1,
    int PageSize = 20,
    OrderStatus? Status = null,
    PaymentStatus? PaymentStatus = null,
    string? OrderNumber = null);
