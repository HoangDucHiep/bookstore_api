using BookStore.Application.Catalog.Books;

namespace BookStore.Application.Carts;

/// <summary>
/// Một dòng sách trong giỏ hàng.
/// <see cref="SellingPrice"/> là <c>DiscountPrice ?? Price</c>;
/// <see cref="LineTotal"/> bằng <c>SellingPrice * Quantity</c>;
/// <see cref="IsValid"/> là <c>false</c> kèm <see cref="InvalidReason"/> (<c>Deleted</c>, <c>Discontinued</c>, <c>ExceedsStock</c>) khi không thể checkout.
/// </summary>
public record CartItemResponse(
    Guid Id,
    Guid BookId,
    string Title,
    string Slug,
    decimal Price,
    decimal? DiscountPrice,
    decimal SellingPrice,
    int Quantity,
    int Stock,
    decimal LineTotal,
    bool IsValid,
    string? InvalidReason,
    string? PrimaryThumbnailUrl,
    IReadOnlyList<BookAuthorResponse> Authors);
