namespace BookStore.Application.Catalog;

public record CatalogListQuery(int Page = 1, int PageSize = 20, string? Search = null);
