using BookStore.Application.Common.Models;

namespace BookStore.Application.Catalog.Books;

public interface IBookService
{
    Task<PagedResult<BookListItemResponse>> ListAsync(CatalogListQuery query, CancellationToken cancellationToken);
    Task<PagedResult<BookListItemResponse>> SearchAsync(BookListQuery query, CancellationToken cancellationToken);
    Task<IReadOnlyList<BookListItemResponse>> GetRelatedAsync(Guid id, RelatedBooksQuery query, CancellationToken cancellationToken);
    Task<PagedResult<BookListItemResponse>> GetBestSellersAsync(FeaturedBooksQuery query, CancellationToken cancellationToken);
    Task<PagedResult<BookListItemResponse>> GetNewestAsync(FeaturedBooksQuery query, CancellationToken cancellationToken);
    Task<BookDetailResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<BookDetailResponse> GetBySlugAsync(string slug, CancellationToken cancellationToken);

    /// <summary>Guid thì tra theo ID, còn lại tra theo slug; không thấy thì NotFound.</summary>
    Task<BookDetailResponse> GetByIdOrSlugAsync(string idOrSlug, CancellationToken cancellationToken);
    Task<BookDetailResponse> CreateAsync(BookRequest request, CancellationToken cancellationToken);
    Task<BookDetailResponse> UpdateAsync(Guid id, BookRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
