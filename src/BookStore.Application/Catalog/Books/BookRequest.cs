namespace BookStore.Application.Catalog.Books;

/// <summary>Dùng chung cho tạo và cập nhật sách; Slug trống thì tự sinh từ tiêu đề (khi cập nhật thì giữ slug cũ).</summary>
public record BookRequest(
    string Title,
    string? Slug,
    string? Isbn,
    string? Description,
    decimal Price,
    decimal? DiscountPrice,
    int Stock,
    int? PublishedYear,
    int? Pages,
    Guid CategoryId,
    Guid PublisherId,
    IReadOnlyList<Guid> AuthorIds,
    bool IsDiscontinued = false);
