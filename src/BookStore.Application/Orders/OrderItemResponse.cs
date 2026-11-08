namespace BookStore.Application.Orders;

/// <summary>Một dòng hàng của đơn: tên và đơn giá là snapshot tại lúc checkout.</summary>
public record OrderItemResponse(Guid BookId, string Title, decimal UnitPrice, int Quantity, decimal LineTotal);
