using BookStore.Application.Catalog.Books;

namespace BookStore.Application.Wishlist;

/// <summary>
/// Một sách trong wishlist. <see cref="SellingPrice"/> là <c>DiscountPrice ?? Price</c> hiện tại (không lưu giá).
/// Sách đã xóa hoặc ngừng bán vẫn hiện, kèm cờ <see cref="IsDeleted"/>/<see cref="IsDiscontinued"/>;
/// <see cref="IsAvailable"/> chỉ <c>true</c> khi sách còn bán, chưa xóa và còn hàng.
/// </summary>
public record WishlistItemResponse(
    Guid BookId,
    string Title,
    string Slug,
    decimal Price,
    decimal? DiscountPrice,
    decimal SellingPrice,
    bool IsDiscontinued,
    bool IsDeleted,
    bool InStock,
    bool IsAvailable,
    string? PrimaryThumbnailUrl,
    IReadOnlyList<BookAuthorResponse> Authors,
    DateTime AddedAt);
