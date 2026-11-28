namespace BookStore.Application.Orders;

public interface IOrderFulfillmentService
{
    /// <summary>Admin: Processing → Shipping.</summary>
    Task<OrderResponse> ShipAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>Admin: Shipping → Completed; tăng SoldCount một lần và đơn COD thành Paid.</summary>
    Task<OrderResponse> CompleteAsync(Guid orderId, CancellationToken cancellationToken);
}
