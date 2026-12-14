namespace BookStore.Application.Catalog.Books;

public record BookListItemResponse(
    Guid Id,
    string Title,
    string Slug,
    string? Isbn,
    decimal Price,
    decimal? DiscountPrice,
    decimal SellingPrice,
    int Stock,
    bool IsDiscontinued,
    decimal AverageRating,
    int ReviewCount,
    int SoldCount,
    string CategoryName,
    string PublisherName,
    IReadOnlyList<BookAuthorResponse> Authors,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string? CoverUrl = null,
    string? ThumbnailUrl = null);
