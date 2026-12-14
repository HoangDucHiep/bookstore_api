namespace BookStore.Application.Wishlist;

/// <summary>Yêu cầu chuyển một sách từ wishlist sang giỏ hàng; Quantity mặc định 1.</summary>
public record MoveToCartRequest(int Quantity = 1);
