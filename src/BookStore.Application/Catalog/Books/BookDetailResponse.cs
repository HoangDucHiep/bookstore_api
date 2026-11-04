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
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record BookCategoryResponse(Guid Id, string Name, string Slug);

public record BookPublisherResponse(Guid Id, string Name);

public record BookAuthorResponse(Guid Id, string Name);
