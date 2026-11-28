using BookStore.Application.Catalog;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace BookStore.Infrastructure.Caching;

/// <summary>
/// Cài đặt <see cref="ICatalogCache"/> trên <see cref="IMemoryCache"/> với version tăng nguyên tử theo phân vùng.
/// Đọc version trước khi chạy factory để nếu có Invalidate xen ngang trong lúc truy vấn DB, kết quả cũ không ghi đè sang version mới.
/// </summary>
public sealed class MemoryCatalogCache(
    IMemoryCache memoryCache,
    IOptions<CatalogCacheOptions> options) : ICatalogCache
{
    private readonly long[] _versions = new long[Enum.GetValues<CatalogCacheRegion>().Length];

    public async Task<T> GetOrCreateAsync<T>(
        CatalogCacheRegion region,
        string key,
        Func<CancellationToken, Task<T>> factory,
        CancellationToken cancellationToken)
    {
        var expiration = options.Value.Expiration;
        if (expiration <= TimeSpan.Zero)
            return await factory(cancellationToken);

        var version = Interlocked.Read(ref _versions[(int)region]);
        var cacheKey = new CacheKey(region, version, key);
        if (memoryCache.TryGetValue(cacheKey, out T? cached) && cached is not null)
            return cached;

        var value = await factory(cancellationToken);
        if (value is not null)
            memoryCache.Set(cacheKey, value, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = expiration });

        return value;
    }

    public void Invalidate(CatalogCacheRegion region) =>
        Interlocked.Increment(ref _versions[(int)region]);

    private readonly record struct CacheKey(CatalogCacheRegion Region, long Version, string Key);
}
