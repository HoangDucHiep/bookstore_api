namespace BookStore.Application.Carts;

public interface ICartService
{
    Task<CartResponse> GetAsync(CancellationToken cancellationToken);
    Task<CartResponse> AddItemAsync(AddCartItemRequest request, CancellationToken cancellationToken);
    Task<CartResponse> UpdateItemQuantityAsync(Guid bookId, UpdateCartItemRequest request, CancellationToken cancellationToken);
    Task RemoveItemAsync(Guid bookId, CancellationToken cancellationToken);
    Task ClearAsync(CancellationToken cancellationToken);
}
