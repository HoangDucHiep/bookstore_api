namespace BookStore.Application.Catalog;

/// <summary>Cache đọc cho dữ liệu catalog công khai (chỉ lưu DTO, không lưu entity hoặc dữ liệu theo user).</summary>
public interface ICatalogCache
{
    Task<T> GetOrCreateAsync<T>(
        CatalogCacheRegion region,
        string key,
        Func<CancellationToken, Task<T>> factory,
        CancellationToken cancellationToken);

    void Invalidate(CatalogCacheRegion region);
}
