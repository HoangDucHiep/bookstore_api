using BookStore.Application.Carts;
using BookStore.Application.Common.Models;

namespace BookStore.Application.Wishlist;

public interface IWishlistService
{
    Task<PagedResult<WishlistItemResponse>> ListAsync(WishlistListQuery query, CancellationToken cancellationToken);
    Task AddItemAsync(AddWishlistItemRequest request, CancellationToken cancellationToken);
    Task RemoveItemAsync(Guid bookId, CancellationToken cancellationToken);
    Task<CartResponse> MoveToCartAsync(Guid bookId, MoveToCartRequest request, CancellationToken cancellationToken);
}
