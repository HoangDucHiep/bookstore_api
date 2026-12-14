namespace BookStore.Application.Carts;

/// <summary>Yêu cầu thêm sách vào giỏ hàng (nếu sách đã có trong giỏ thì cộng dồn số lượng).</summary>
public record AddCartItemRequest(Guid BookId, int Quantity);
