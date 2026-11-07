namespace BookStore.Application.Carts;

public interface ICartService
{
    Task<CartResponse> GetAsync(CancellationToken cancellationToken);

    /// <summary>Như <see cref="GetAsync(CancellationToken)"/>, kèm preview coupon trên subtotal phía server khi <paramref name="couponCode"/> có giá trị.</summary>
    Task<CartResponse> GetWithCouponAsync(string? couponCode, CancellationToken cancellationToken);

    Task<CartResponse> AddItemAsync(AddCartItemRequest request, CancellationToken cancellationToken);
    /// <summary>Đảm bảo sách có trong giỏ mà không cộng dồn nếu đã có; cùng quy tắc với AddItemAsync.</summary>
    Task<CartResponse> EnsureItemAsync(Guid bookId, int quantity, CancellationToken cancellationToken);
    Task<CartResponse> UpdateItemQuantityAsync(Guid bookId, UpdateCartItemRequest request, CancellationToken cancellationToken);
    Task RemoveItemAsync(Guid bookId, CancellationToken cancellationToken);
    Task ClearAsync(CancellationToken cancellationToken);
}
