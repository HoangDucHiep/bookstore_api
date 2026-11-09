using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Catalog;
using BookStore.Application.Catalog.Authors;
using BookStore.Application.Catalog.Books;
using BookStore.Application.Catalog.Categories;
using BookStore.Application.Catalog.Publishers;
using BookStore.Application.Common.Models;
using BookStore.Infrastructure.Persistence;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace BookStore.IntegrationTests.Catalog;

[Collection(PostgresCollection.Name)]
public class CatalogCacheTests(PostgresFixture postgres) : CatalogApiTestBase(postgres)
{
    private const string CategoriesPublicUrl = "/api/v1/categories";
    private const string CategoriesAdminUrl = "/api/v1/admin/categories";
    private const string BooksPublicUrl = "/api/v1/books";
    private const string BooksAdminUrl = "/api/v1/admin/books";

    private async Task<T> PostAsync<T>(HttpClient client, string url, string token, object body)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(body),
        };
        req.Headers.Authorization = new("Bearer", token);
        var resp = await client.SendAsync(req);
        resp.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await resp.Content.ReadFromJsonAsync<T>())!;
    }

    private (WebApplicationFactory<Program> Factory, HttpClient Client, SqlCommandCounter Counter) CreateInstrumentedClient()
    {
        var counter = new SqlCommandCounter();
        var factory = new BookStoreApiFactory(Db.Database.GetConnectionString()!)
            .WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                var descriptor = services.Single(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
                services.Remove(descriptor);
                services.AddDbContext<AppDbContext>(options =>
                    options.UseNpgsql(Db.Database.GetConnectionString()!).AddInterceptors(counter));
            }));
        return (factory, factory.CreateClient(), counter);
    }

    [Fact]
    public async Task CategoryList_CachesReadsAndInvalidatesOnAdminCreateUpdateDelete()
    {
        var admin = await LoginAsAdminAsync();
        var (factory, client, counter) = CreateInstrumentedClient();
        using var _ = factory;
        using var __ = client;
        var cat = await PostAsync<CategoryResponse>(client, CategoriesAdminUrl, admin, new CategoryRequest("Văn học"));

        // Lần đọc 1: miss cache (2 SQL: COUNT + SELECT); lần đọc 2: hit cache (0 SQL).
        counter.Reset();
        var first = (await (await client.GetAsync(CategoriesPublicUrl))
            .Content.ReadFromJsonAsync<PagedResult<CategoryResponse>>())!;
        var firstSql = counter.Count;

        counter.Reset();
        var second = (await (await client.GetAsync(CategoriesPublicUrl))
            .Content.ReadFromJsonAsync<PagedResult<CategoryResponse>>())!;
        var secondSql = counter.Count;

        first.Items.Should().ContainSingle().Which.Name.Should().Be("Văn học");
        second.Items.Should().ContainSingle().Which.Name.Should().Be("Văn học");
        firstSql.Should().Be(2);
        secondSql.Should().Be(0);

        // Admin sửa danh mục -> lần đọc sau thấy ngay dữ liệu mới.
        var updateReq = new HttpRequestMessage(HttpMethod.Put, $"{CategoriesAdminUrl}/{cat.Id}")
        {
            Content = JsonContent.Create(new CategoryRequest("Văn học hiện đại")),
        };
        updateReq.Headers.Authorization = new("Bearer", admin);
        (await client.SendAsync(updateReq)).StatusCode.Should().Be(HttpStatusCode.OK);

        var afterUpdate = (await (await client.GetAsync(CategoriesPublicUrl))
            .Content.ReadFromJsonAsync<PagedResult<CategoryResponse>>())!;
        afterUpdate.Items.Should().ContainSingle().Which.Name.Should().Be("Văn học hiện đại");

        // Admin tạo thêm danh mục -> thấy ngay dữ liệu mới.
        var created2 = await PostAsync<CategoryResponse>(client, CategoriesAdminUrl, admin, new CategoryRequest("Khoa học"));
        var afterCreate = (await (await client.GetAsync(CategoriesPublicUrl))
            .Content.ReadFromJsonAsync<PagedResult<CategoryResponse>>())!;
        afterCreate.TotalCount.Should().Be(2);

        // Admin xóa danh mục -> biến mất ở lần đọc sau.
        var deleteReq = new HttpRequestMessage(HttpMethod.Delete, $"{CategoriesAdminUrl}/{created2.Id}");
        deleteReq.Headers.Authorization = new("Bearer", admin);
        (await client.SendAsync(deleteReq)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var afterDelete = (await (await client.GetAsync(CategoriesPublicUrl))
            .Content.ReadFromJsonAsync<PagedResult<CategoryResponse>>())!;
        afterDelete.TotalCount.Should().Be(1);
        afterDelete.Items.Should().ContainSingle().Which.Id.Should().Be(cat.Id);
    }

    [Fact]
    public async Task CategoryList_SearchOrOutOfRangePage_BypassesCacheAndStaysFresh()
    {
        var admin = await LoginAsAdminAsync();
        var (factory, client, counter) = CreateInstrumentedClient();
        using var _ = factory;
        using var __ = client;
        var cat = await PostAsync<CategoryResponse>(client, CategoriesAdminUrl, admin, new CategoryRequest("Khoa học"));

        foreach (var url in new[] { $"{CategoriesPublicUrl}?search=khoa", $"{CategoriesPublicUrl}?page=5000" })
        {
            await client.GetAsync(url);
            counter.Reset();
            await client.GetAsync(url);
            counter.Count.Should().BeGreaterThan(0, $"{url} must not be served from cache");
        }

        var update = new HttpRequestMessage(HttpMethod.Put, $"{CategoriesAdminUrl}/{cat.Id}")
        {
            Content = JsonContent.Create(new CategoryRequest("Khoa học mới")),
        };
        update.Headers.Authorization = new("Bearer", admin);
        (await client.SendAsync(update)).StatusCode.Should().Be(HttpStatusCode.OK);

        var searched = (await (await client.GetAsync($"{CategoriesPublicUrl}?search=khoa"))
            .Content.ReadFromJsonAsync<PagedResult<CategoryResponse>>())!;
        searched.Items.Should().ContainSingle().Which.Name.Should().Be("Khoa học mới");
    }

    [Fact]
    public async Task CategoryList_DifferentQueryParameters_DoNotCollideInCache()
    {
        var admin = await LoginAsAdminAsync();
        await SendAsync(HttpMethod.Post, CategoriesAdminUrl, admin, new CategoryRequest("Khoa học"));
        await SendAsync(HttpMethod.Post, CategoriesAdminUrl, admin, new CategoryRequest("Kinh tế"));
        await SendAsync(HttpMethod.Post, CategoriesAdminUrl, admin, new CategoryRequest("Lịch sử"));

        var searchKhoa = (await (await SendAsync(HttpMethod.Get, $"{CategoriesPublicUrl}?search=khoa"))
            .Content.ReadFromJsonAsync<PagedResult<CategoryResponse>>())!;
        var searchKinh = (await (await SendAsync(HttpMethod.Get, $"{CategoriesPublicUrl}?search=kinh"))
            .Content.ReadFromJsonAsync<PagedResult<CategoryResponse>>())!;
        var page2 = (await (await SendAsync(HttpMethod.Get, $"{CategoriesPublicUrl}?page=2&pageSize=2"))
            .Content.ReadFromJsonAsync<PagedResult<CategoryResponse>>())!;

        searchKhoa.Items.Should().ContainSingle().Which.Name.Should().Be("Khoa học");
        searchKinh.Items.Should().ContainSingle().Which.Name.Should().Be("Kinh tế");
        page2.Items.Should().ContainSingle().Which.Name.Should().Be("Lịch sử");
    }

    [Fact]
    public async Task FeaturedLists_CacheReadsAndInvalidateOnBookDeleteUpdateCreateAndCategoryUpdate()
    {
        var admin = await LoginAsAdminAsync();
        var (factory, client, counter) = CreateInstrumentedClient();
        using var _ = factory;
        using var __ = client;

        var cat = await PostAsync<CategoryResponse>(client, CategoriesAdminUrl, admin, new CategoryRequest("Tiểu thuyết"));
        var pub = await PostAsync<PublisherResponse>(client, "/api/v1/admin/publishers", admin, new PublisherRequest("NXB Trẻ"));
        var author = await PostAsync<AuthorResponse>(client, "/api/v1/admin/authors", admin, new AuthorRequest("Nguyễn Nhật Ánh"));

        var book1 = await PostAsync<BookDetailResponse>(client, BooksAdminUrl, admin,
            new BookRequest("Sách A", null, null, null, 100_000, null, 5, 2024, 200, cat.Id, pub.Id, [author.Id]));
        var book2 = await PostAsync<BookDetailResponse>(client, BooksAdminUrl, admin,
            new BookRequest("Sách B", null, null, null, 120_000, null, 5, 2024, 200, cat.Id, pub.Id, [author.Id]));

        // Warm cache cho best-sellers và newest.
        counter.Reset();
        (await client.GetAsync($"{BooksPublicUrl}/best-sellers")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"{BooksPublicUrl}/newest")).StatusCode.Should().Be(HttpStatusCode.OK);
        counter.Count.Should().Be(4);

        // Lần đọc 2 hit cache (0 SQL).
        counter.Reset();
        var cachedBest = (await (await client.GetAsync($"{BooksPublicUrl}/best-sellers"))
            .Content.ReadFromJsonAsync<PagedResult<BookListItemResponse>>())!;
        var cachedNew = (await (await client.GetAsync($"{BooksPublicUrl}/newest"))
            .Content.ReadFromJsonAsync<PagedResult<BookListItemResponse>>())!;
        counter.Count.Should().Be(0);
        cachedBest.TotalCount.Should().Be(2);
        cachedNew.TotalCount.Should().Be(2);

        // Xóa mềm book2 -> biến mất ngay khỏi cả best-sellers và newest dù vừa được cache.
        var deleteReq = new HttpRequestMessage(HttpMethod.Delete, $"{BooksAdminUrl}/{book2.Id}");
        deleteReq.Headers.Authorization = new("Bearer", admin);
        (await client.SendAsync(deleteReq)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var bestAfterDelete = (await (await client.GetAsync($"{BooksPublicUrl}/best-sellers"))
            .Content.ReadFromJsonAsync<PagedResult<BookListItemResponse>>())!;
        var newAfterDelete = (await (await client.GetAsync($"{BooksPublicUrl}/newest"))
            .Content.ReadFromJsonAsync<PagedResult<BookListItemResponse>>())!;
        bestAfterDelete.Items.Select(b => b.Id).Should().Equal(book1.Id);
        newAfterDelete.Items.Select(b => b.Id).Should().Equal(book1.Id);

        // Cập nhật sách -> thấy ngay giá mới.
        var updateBookReq = new HttpRequestMessage(HttpMethod.Put, $"{BooksAdminUrl}/{book1.Id}")
        {
            Content = JsonContent.Create(new BookRequest(
                "Sách A mới", null, null, null, 100_000, 75_000, 5, 2024, 200, cat.Id, pub.Id, [author.Id])),
        };
        updateBookReq.Headers.Authorization = new("Bearer", admin);
        (await client.SendAsync(updateBookReq)).StatusCode.Should().Be(HttpStatusCode.OK);

        var newAfterBookUpdate = (await (await client.GetAsync($"{BooksPublicUrl}/newest"))
            .Content.ReadFromJsonAsync<PagedResult<BookListItemResponse>>())!;
        newAfterBookUpdate.Items[0].Title.Should().Be("Sách A mới");
        newAfterBookUpdate.Items[0].SellingPrice.Should().Be(75_000);

        // Cập nhật tên danh mục -> CategoryName trong danh sách sách nổi bật cũng được làm mới.
        var updateCatReq = new HttpRequestMessage(HttpMethod.Put, $"{CategoriesAdminUrl}/{cat.Id}")
        {
            Content = JsonContent.Create(new CategoryRequest("Văn học thiếu nhi")),
        };
        updateCatReq.Headers.Authorization = new("Bearer", admin);
        (await client.SendAsync(updateCatReq)).StatusCode.Should().Be(HttpStatusCode.OK);

        var newAfterCatUpdate = (await (await client.GetAsync($"{BooksPublicUrl}/newest"))
            .Content.ReadFromJsonAsync<PagedResult<BookListItemResponse>>())!;
        newAfterCatUpdate.Items[0].CategoryName.Should().Be("Văn học thiếu nhi");
    }

    [Fact]
    public async Task CachedDtos_AreImmutableAndNotMutatedBetweenCallers()
    {
        var admin = await LoginAsAdminAsync();
        var (factory, client, _) = CreateInstrumentedClient();
        using var _1 = factory;
        using var _2 = client;
        var cat = await PostAsync<CategoryResponse>(client, CategoriesAdminUrl, admin, new CategoryRequest("Văn học"));
        var pub = await PostAsync<PublisherResponse>(client, "/api/v1/admin/publishers", admin, new PublisherRequest("NXB Trẻ"));
        var author = await PostAsync<AuthorResponse>(client, "/api/v1/admin/authors", admin, new AuthorRequest("Tác giả"));
        await PostAsync<BookDetailResponse>(client, BooksAdminUrl, admin,
            new BookRequest("Sách test", null, null, null, 100_000, null, 5, 2024, 200, cat.Id, pub.Id, [author.Id]));

        using var scope1 = factory.Services.CreateScope();
        var catService1 = scope1.ServiceProvider.GetRequiredService<ICategoryService>();
        var bookService1 = scope1.ServiceProvider.GetRequiredService<IBookService>();

        var cats1 = await catService1.ListAsync(new CatalogListQuery(), CancellationToken.None);
        var books1 = await bookService1.GetBestSellersAsync(new FeaturedBooksQuery(), CancellationToken.None);

        // Caller đầu tiên cố gắng sửa collection bên trong DTO trả về từ cache phải bị từ chối.
        cats1.Items.Should().NotBeOfType<List<CategoryResponse>>();
        ((IList<CategoryResponse>)cats1.Items).Invoking(l => l.Clear()).Should().Throw<NotSupportedException>();
        books1.Items.Should().NotBeOfType<List<BookListItemResponse>>();
        ((IList<BookListItemResponse>)books1.Items).Invoking(l => l.Clear()).Should().Throw<NotSupportedException>();
        ((IList<BookAuthorResponse>)books1.Items[0].Authors).Invoking(l => l.Clear()).Should().Throw<NotSupportedException>();

        using var scope2 = factory.Services.CreateScope();
        var catService2 = scope2.ServiceProvider.GetRequiredService<ICategoryService>();
        var bookService2 = scope2.ServiceProvider.GetRequiredService<IBookService>();

        var cats2 = await catService2.ListAsync(new CatalogListQuery(), CancellationToken.None);
        var books2 = await bookService2.GetBestSellersAsync(new FeaturedBooksQuery(), CancellationToken.None);

        cats2.Items.Should().ContainSingle().Which.Id.Should().Be(cat.Id);
        books2.Items.Should().ContainSingle().Which.Authors.Should().ContainSingle();
    }

    private sealed class SqlCommandCounter : DbCommandInterceptor
    {
        public int Count { get; private set; }

        public void Reset() => Count = 0;

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
        {
            Count++;
            return base.ReaderExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Count++;
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
