using BookStore.Application.Common.Models;

namespace BookStore.Application.Catalog.Categories;

public interface ICategoryService
{
    Task<PagedResult<CategoryResponse>> ListAsync(CatalogListQuery query, CancellationToken cancellationToken);
    Task<CategoryResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<CategoryResponse> CreateAsync(CategoryRequest request, CancellationToken cancellationToken);
    Task<CategoryResponse> UpdateAsync(Guid id, CategoryRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
