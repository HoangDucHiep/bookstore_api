using BookStore.Domain.Orders;

namespace BookStore.Application.Orders;

/// <summary>Admin chuyển đơn sang Shipping, Completed hoặc Cancelled; <see cref="Reason"/> chỉ dùng khi hủy.</summary>
public record UpdateOrderStatusRequest(OrderStatus? Status, string? Reason);
