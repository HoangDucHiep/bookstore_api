using BookStore.Application.Catalog;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace BookStore.Infrastructure.Caching;

/// <summary>
/// Cài đặt <see cref="ICatalogCache"/> trên <see cref="IMemoryCache"/> với version tăng nguyên tử theo phân vùng.
/// Đọc version trước khi chạy factory để nếu có Invalidate xen ngang trong lúc truy vấn DB, kết quả cũ không ghi đè sang version mới.
/// </summary>
public sealed class MemoryCatalogCache(
    IMemoryCache memoryCache,
    IOptions<CatalogCacheOptions> options) : ICatalogCache
{
    private readonly RegionState[] _regions = Enumerable
        .Range(0, Enum.GetValues<CatalogCacheRegion>().Length)
        .Select(_ => new RegionState(0, new CancellationTokenSource()))
        .ToArray();

    private readonly Lock _invalidateLock = new();

    public async Task<T> GetOrCreateAsync<T>(
        CatalogCacheRegion region,
        string key,
        Func<CancellationToken, Task<T>> factory,
        CancellationToken cancellationToken)
    {
        var expiration = options.Value.Expiration;
        if (expiration <= TimeSpan.Zero)
            return await factory(cancellationToken);

        var state = Volatile.Read(ref _regions[(int)region]);
        var cacheKey = new CacheKey(region, state.Version, key);
        if (memoryCache.TryGetValue(cacheKey, out T? cached) && cached is not null)
            return cached;

        var value = await factory(cancellationToken);
        if (value is not null)
            memoryCache.Set(cacheKey, value, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = expiration,
                // Size = 1 để SizeLimit của cache chính là số entry tối đa; token để Invalidate đuổi entry cũ ngay.
                Size = 1,
                ExpirationTokens = { new CancellationChangeToken(state.Cts.Token) },
            });

        return value;
    }

    public void Invalidate(CatalogCacheRegion region)
    {
        RegionState old;
        lock (_invalidateLock)
        {
            old = _regions[(int)region];
            Volatile.Write(ref _regions[(int)region], new RegionState(old.Version + 1, new CancellationTokenSource()));
        }

        // Hủy sau khi đã đổi version: entry version cũ bị loại ngay thay vì chờ hết TTL.
        old.Cts.Cancel();
        old.Cts.Dispose();
    }

    private sealed record RegionState(long Version, CancellationTokenSource Cts);

    private readonly record struct CacheKey(CatalogCacheRegion Region, long Version, string Key);
}
