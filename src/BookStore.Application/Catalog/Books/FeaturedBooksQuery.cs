namespace BookStore.Application.Catalog.Books;

/// <summary>Tham số phân trang cho các danh sách sách nổi bật công khai (bán chạy, mới nhất).</summary>
public record FeaturedBooksQuery(int Page = 1, int PageSize = 20);
