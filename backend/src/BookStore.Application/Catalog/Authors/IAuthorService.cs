using BookStore.Application.Common.Models;

namespace BookStore.Application.Catalog.Authors;

public interface IAuthorService
{
    Task<PagedResult<AuthorResponse>> ListAsync(CatalogListQuery query, CancellationToken cancellationToken);
    Task<AuthorResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<AuthorResponse> CreateAsync(AuthorRequest request, CancellationToken cancellationToken);
    Task<AuthorResponse> UpdateAsync(Guid id, AuthorRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
