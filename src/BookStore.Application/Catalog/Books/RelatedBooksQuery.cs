namespace BookStore.Application.Catalog.Books;

/// <summary>Tham số truy vấn sách liên quan cùng danh mục.</summary>
public record RelatedBooksQuery(int Limit = 8);
