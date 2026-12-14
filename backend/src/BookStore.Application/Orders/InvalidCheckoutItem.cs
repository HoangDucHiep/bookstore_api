namespace BookStore.Application.Orders;

/// <summary>Một dòng giỏ hàng không checkout được; <see cref="Reason"/> lấy từ <c>CartItemInvalidReasons</c>.</summary>
public record InvalidCheckoutItem(Guid BookId, string Title, string Reason, int RequestedQuantity, int AvailableStock);
