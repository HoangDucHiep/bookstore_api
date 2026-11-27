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
    string CategoryName,
    string PublisherName,
    DateTime CreatedAt,
    DateTime UpdatedAt);
