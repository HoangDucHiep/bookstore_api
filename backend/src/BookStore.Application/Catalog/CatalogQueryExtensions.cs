using BookStore.Application.Common.Models;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Catalog;

internal static class CatalogQueryExtensions
{
    public static Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query, CatalogListQuery paging, CancellationToken cancellationToken) =>
        query.ToPagedResultAsync(paging.Page, paging.PageSize, cancellationToken);

    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query, int page, int pageSize, CancellationToken cancellationToken)
    {
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<T>(items, page, pageSize, total);
    }
}
