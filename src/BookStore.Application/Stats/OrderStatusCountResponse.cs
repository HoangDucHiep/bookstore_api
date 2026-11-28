using BookStore.Domain.Orders;

namespace BookStore.Application.Stats;

public record OrderStatusCountResponse(OrderStatus Status, int Count);
