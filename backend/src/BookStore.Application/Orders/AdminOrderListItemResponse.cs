using BookStore.Domain.Orders;

namespace BookStore.Application.Orders;

/// <summary>Tóm tắt đơn hàng trong danh sách Admin.</summary>
public record AdminOrderListItemResponse(
    Guid Id,
    string OrderNumber,
    OrderStatus Status,
    PaymentMethod PaymentMethod,
    PaymentStatus PaymentStatus,
    decimal Total,
    string CustomerEmail,
    string CustomerFullName,
    DateTime CreatedAt);
