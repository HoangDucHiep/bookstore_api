namespace BookStore.Application.Carts;

public interface ICartService
{
    Task<CartResponse> GetAsync(CancellationToken cancellationToken);

    /// <summary>Như <see cref="GetAsync(CancellationToken)"/>, kèm preview coupon trên subtotal phía server khi <paramref name="couponCode"/> có giá trị.</summary>
    Task<CartResponse> GetAsync(string? couponCode, CancellationToken cancellationToken);

    Task<CartResponse> AddItemAsync(AddCartItemRequest request, CancellationToken cancellationToken);
    Task<CartResponse> UpdateItemQuantityAsync(Guid bookId, UpdateCartItemRequest request, CancellationToken cancellationToken);
    Task RemoveItemAsync(Guid bookId, CancellationToken cancellationToken);
    Task ClearAsync(CancellationToken cancellationToken);
}
