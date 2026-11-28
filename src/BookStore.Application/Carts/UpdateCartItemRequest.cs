namespace BookStore.Application.Carts;

/// <summary>Yêu cầu cập nhật số lượng của một sách trong giỏ hàng.</summary>
public record UpdateCartItemRequest(int Quantity);
