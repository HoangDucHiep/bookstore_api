using BookStore.Domain.Orders;

namespace BookStore.Application.Orders;

/// <summary>Tóm tắt một đơn trong danh sách lịch sử đơn của khách; <c>ItemCount</c> là số dòng sản phẩm trong đơn.</summary>
public record OrderListItemResponse(
    Guid Id,
    string OrderNumber,
    OrderStatus Status,
    PaymentStatus PaymentStatus,
    decimal Total,
    int ItemCount,
    DateTime CreatedAt);
