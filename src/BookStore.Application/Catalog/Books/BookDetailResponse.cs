using BookStore.Application.Catalog.Books.Images;

namespace BookStore.Application.Catalog.Books;

public record BookDetailResponse(
    Guid Id,
    string Title,
    string Slug,
    string? Isbn,
    string? Description,
    decimal Price,
    decimal? DiscountPrice,
    decimal SellingPrice,
    int Stock,
    int? PublishedYear,
    int? Pages,
    bool IsDiscontinued,
    decimal AverageRating,
    int ReviewCount,
    int SoldCount,
    BookCategoryResponse Category,
    BookPublisherResponse Publisher,
    IReadOnlyList<BookAuthorResponse> Authors,
    IReadOnlyList<BookImageResponse> Images,
    DateTime CreatedAt,
    DateTime UpdatedAt);
