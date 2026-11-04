using BookStore.Application.Common.Models;

namespace BookStore.Application.Catalog.Publishers;

public interface IPublisherService
{
    Task<PagedResult<PublisherResponse>> ListAsync(CatalogListQuery query, CancellationToken cancellationToken);
    Task<PublisherResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<PublisherResponse> CreateAsync(PublisherRequest request, CancellationToken cancellationToken);
    Task<PublisherResponse> UpdateAsync(Guid id, PublisherRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
