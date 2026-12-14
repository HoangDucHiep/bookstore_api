using BookStore.Application.Catalog;
using BookStore.Infrastructure.Caching;
using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace BookStore.UnitTests.Catalog;

public class MemoryCatalogCacheTests
{
    private static MemoryCatalogCache CreateCache(TimeSpan? expiration = null, MemoryCache? memory = null) =>
        new(
            memory ?? new MemoryCache(new MemoryCacheOptions { SizeLimit = 1000 }),
            Options.Create(new CatalogCacheOptions { Expiration = expiration ?? TimeSpan.FromMinutes(5) }));

    [Fact]
    public async Task GetOrCreateAsync_ManyDistinctKeys_NeverExceedsSizeLimit()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions { SizeLimit = 50, TrackStatistics = true });
        var cache = CreateCache(memory: memory);

        for (var i = 0; i < 500; i++)
            await cache.GetOrCreateAsync(CatalogCacheRegion.Categories, $"k{i}", _ => Task.FromResult(i), CancellationToken.None);

        memory.GetCurrentStatistics()!.CurrentEntryCount.Should().BeLessThanOrEqualTo(50);
    }

    [Fact]
    public async Task Invalidate_RemovesOldVersionEntriesPromptly()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions { SizeLimit = 1000, TrackStatistics = true });
        var cache = CreateCache(memory: memory);
        for (var i = 0; i < 10; i++)
            await cache.GetOrCreateAsync(CatalogCacheRegion.Books, $"k{i}", _ => Task.FromResult(i), CancellationToken.None);
        memory.GetCurrentStatistics()!.CurrentEntryCount.Should().Be(10);

        cache.Invalidate(CatalogCacheRegion.Books);

        // MemoryCache gỡ entry khi token bị hủy trên thread pool nên chờ ngắn thay vì kiểm tra ngay.
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (memory.GetCurrentStatistics()!.CurrentEntryCount > 0 && DateTime.UtcNow < deadline)
            await Task.Delay(10);

        memory.GetCurrentStatistics()!.CurrentEntryCount.Should().Be(0);
    }

    [Fact]
    public async Task GetOrCreateAsync_SameRegionAndKey_ReturnsCachedValueWithoutRecomputing()
    {
        var cache = CreateCache();
        var calls = 0;

        var first = await cache.GetOrCreateAsync(CatalogCacheRegion.Categories, "k1", _ =>
        {
            calls++;
            return Task.FromResult("value-1");
        }, CancellationToken.None);

        var second = await cache.GetOrCreateAsync(CatalogCacheRegion.Categories, "k1", _ =>
        {
            calls++;
            return Task.FromResult("value-2");
        }, CancellationToken.None);

        first.Should().Be("value-1");
        second.Should().Be("value-1");
        calls.Should().Be(1);
    }

    [Fact]
    public async Task GetOrCreateAsync_DifferentKeysOrRegions_DoNotCollide()
    {
        var cache = CreateCache();

        var cat = await cache.GetOrCreateAsync(CatalogCacheRegion.Categories, "p1", _ => Task.FromResult("cat"), CancellationToken.None);
        var book = await cache.GetOrCreateAsync(CatalogCacheRegion.Books, "p1", _ => Task.FromResult("book"), CancellationToken.None);
        var cat2 = await cache.GetOrCreateAsync(CatalogCacheRegion.Categories, "p2", _ => Task.FromResult("cat2"), CancellationToken.None);

        cat.Should().Be("cat");
        book.Should().Be("book");
        cat2.Should().Be("cat2");
    }

    [Fact]
    public async Task Invalidate_OnlyClearsTargetRegion()
    {
        var cache = CreateCache();
        var catCalls = 0;
        var bookCalls = 0;

        await cache.GetOrCreateAsync(CatalogCacheRegion.Categories, "k", _ => Task.FromResult(++catCalls), CancellationToken.None);
        await cache.GetOrCreateAsync(CatalogCacheRegion.Books, "k", _ => Task.FromResult(++bookCalls), CancellationToken.None);

        cache.Invalidate(CatalogCacheRegion.Categories);

        var catAfter = await cache.GetOrCreateAsync(CatalogCacheRegion.Categories, "k", _ => Task.FromResult(++catCalls), CancellationToken.None);
        var bookAfter = await cache.GetOrCreateAsync(CatalogCacheRegion.Books, "k", _ => Task.FromResult(++bookCalls), CancellationToken.None);

        catAfter.Should().Be(2);
        bookAfter.Should().Be(1);
    }

    [Fact]
    public async Task Invalidate_DuringInFlightFactory_DoesNotCacheStaleResultForNextReader()
    {
        var cache = CreateCache();
        var started = new TaskCompletionSource();
        var release = new TaskCompletionSource();

        var inFlight = cache.GetOrCreateAsync(CatalogCacheRegion.Categories, "k", async _ =>
        {
            started.SetResult();
            await release.Task;
            return "stale";
        }, CancellationToken.None);

        await started.Task;
        cache.Invalidate(CatalogCacheRegion.Categories);
        release.SetResult();
        await inFlight;

        var next = await cache.GetOrCreateAsync(CatalogCacheRegion.Categories, "k", _ => Task.FromResult("fresh"), CancellationToken.None);

        next.Should().Be("fresh");
    }

    [Fact]
    public async Task GetOrCreateAsync_AfterAbsoluteExpiration_Recomputes()
    {
        var cache = CreateCache(TimeSpan.FromMilliseconds(40));
        var calls = 0;

        var first = await cache.GetOrCreateAsync(CatalogCacheRegion.Books, "k", _ => Task.FromResult(++calls), CancellationToken.None);
        await Task.Delay(80);
        var second = await cache.GetOrCreateAsync(CatalogCacheRegion.Books, "k", _ => Task.FromResult(++calls), CancellationToken.None);

        first.Should().Be(1);
        second.Should().Be(2);
    }

    [Fact]
    public async Task GetOrCreateAsync_ZeroExpiration_BypassesCache()
    {
        var cache = CreateCache(TimeSpan.Zero);
        var calls = 0;

        var first = await cache.GetOrCreateAsync(CatalogCacheRegion.Books, "k", _ => Task.FromResult(++calls), CancellationToken.None);
        var second = await cache.GetOrCreateAsync(CatalogCacheRegion.Books, "k", _ => Task.FromResult(++calls), CancellationToken.None);

        first.Should().Be(1);
        second.Should().Be(2);
    }
}
