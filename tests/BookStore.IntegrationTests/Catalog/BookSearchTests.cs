using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Catalog.Authors;
using BookStore.Application.Catalog.Books;
using BookStore.Application.Catalog.Categories;
using BookStore.Application.Catalog.Publishers;
using BookStore.Application.Common.Models;
using BookStore.Infrastructure.Persistence;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace BookStore.IntegrationTests.Catalog;

[Collection(PostgresCollection.Name)]
public class BookSearchTests(PostgresFixture postgres) : CatalogApiTestBase(postgres)
{
    private const string PublicUrl = "/api/v1/books";
    private const string AdminUrl = "/api/v1/admin/books";

    private async Task<T> PostAsync<T>(string url, string token, object body)
    {
        var response = await SendAsync(HttpMethod.Post, url, token, body);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private async Task<CategoryResponse> CreateCategoryAsync(string admin, string name, Guid? parentId = null) =>
        await PostAsync<CategoryResponse>("/api/v1/admin/categories", admin, new CategoryRequest(name, ParentId: parentId));

    private async Task<PublisherResponse> CreatePublisherAsync(string admin, string name) =>
        await PostAsync<PublisherResponse>("/api/v1/admin/publishers", admin, new PublisherRequest(name));

    private async Task<AuthorResponse> CreateAuthorAsync(string admin, string name) =>
        await PostAsync<AuthorResponse>("/api/v1/admin/authors", admin, new AuthorRequest(name));

    private Task<BookDetailResponse> CreateBookAsync(
        string admin,
        string title,
        Guid categoryId,
        Guid publisherId,
        IReadOnlyList<Guid> authorIds,
        decimal price = 100_000,
        decimal? discountPrice = null,
        int stock = 10,
        string? isbn = null,
        bool isDiscontinued = false) =>
        PostAsync<BookDetailResponse>(AdminUrl, admin, new BookRequest(
            title, null, isbn, "Mô tả", price, discountPrice, stock, 2024, 250,
            categoryId, publisherId, authorIds, isDiscontinued));

    private async Task SetStatsAsync(Guid bookId, decimal averageRating, int reviewCount, int soldCount)
    {
        var book = await Db.Books.SingleAsync(b => b.Id == bookId);
        Db.Entry(book).Property(b => b.AverageRating).CurrentValue = averageRating;
        Db.Entry(book).Property(b => b.ReviewCount).CurrentValue = reviewCount;
        Db.Entry(book).Property(b => b.SoldCount).CurrentValue = soldCount;
        await Db.SaveChangesAsync();
    }

    private async Task<PagedResult<BookListItemResponse>> GetBooksAsync(string queryString = "")
    {
        var url = string.IsNullOrEmpty(queryString) ? PublicUrl : $"{PublicUrl}?{queryString}";
        var response = await SendAsync(HttpMethod.Get, url);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<PagedResult<BookListItemResponse>>())!;
    }

    [Fact]
    public async Task PublicList_ExcludesDeletedBooks_IncludesDiscontinuedWithFlag()
    {
        var admin = await LoginAsAdminAsync();
        var cat = await CreateCategoryAsync(admin, "Văn học");
        var pub = await CreatePublisherAsync(admin, "NXB Trẻ");
        var author = await CreateAuthorAsync(admin, "Nguyễn Nhật Ánh");

        var active = await CreateBookAsync(admin, "Sách đang bán", cat.Id, pub.Id, [author.Id]);
        var discontinued = await CreateBookAsync(admin, "Sách ngừng bán", cat.Id, pub.Id, [author.Id], isDiscontinued: true);
        var deleted = await CreateBookAsync(admin, "Sách đã xóa", cat.Id, pub.Id, [author.Id]);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{deleted.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var result = await GetBooksAsync();

        result.TotalCount.Should().Be(2);
        result.Items.Select(b => b.Id).Should().BeEquivalentTo([active.Id, discontinued.Id]);
        result.Items.Single(b => b.Id == discontinued.Id).IsDiscontinued.Should().BeTrue();
        result.Items.Single(b => b.Id == active.Id).IsDiscontinued.Should().BeFalse();
    }

    [Fact]
    public async Task Search_MatchesTitleAuthorNameAndIsbn()
    {
        var admin = await LoginAsAdminAsync();
        var cat = await CreateCategoryAsync(admin, "Tiểu thuyết");
        var pub = await CreatePublisherAsync(admin, "NXB Kim Đồng");
        var a1 = await CreateAuthorAsync(admin, "Tô Hoài");
        var a2 = await CreateAuthorAsync(admin, "Nam Cao");

        var byTitle = await CreateBookAsync(admin, "Dế Mèn Phiêu Lưu Ký", cat.Id, pub.Id, [a1.Id], isbn: "978-604-1-00001-1");
        var byAuthor = await CreateBookAsync(admin, "Lão Hạc", cat.Id, pub.Id, [a2.Id], isbn: "978-604-1-00002-2");
        var other = await CreateBookAsync(admin, "Số Đỏ", cat.Id, pub.Id, [a1.Id, a2.Id], isbn: "978-604-1-00003-3");

        (await GetBooksAsync("search=d%E1%BA%BF%20m%C3%A8n")).Items.Select(b => b.Id).Should().Equal(byTitle.Id);
        (await GetBooksAsync("search=nam%20cao")).Items.Select(b => b.Id).Should().BeEquivalentTo([byAuthor.Id, other.Id]);
        (await GetBooksAsync("search=978-604-1-00002")).Items.Select(b => b.Id).Should().Equal(byAuthor.Id);
        (await GetBooksAsync("search=9786041000011")).Items.Select(b => b.Id).Should().Equal(byTitle.Id);
    }

    [Fact]
    public async Task FilterByCategory_ParentIncludesChildCategories_ChildExcludesParentAndSiblings()
    {
        var admin = await LoginAsAdminAsync();
        var parent = await CreateCategoryAsync(admin, "Văn học");
        var child1 = await CreateCategoryAsync(admin, "Tiểu thuyết", parent.Id);
        var child2 = await CreateCategoryAsync(admin, "Truyện ngắn", parent.Id);
        var other = await CreateCategoryAsync(admin, "Khoa học");
        var pub = await CreatePublisherAsync(admin, "NXB Trẻ");
        var author = await CreateAuthorAsync(admin, "Tác giả A");

        var inParent = await CreateBookAsync(admin, "Sách danh mục cha", parent.Id, pub.Id, [author.Id]);
        var inChild1 = await CreateBookAsync(admin, "Sách con 1", child1.Id, pub.Id, [author.Id]);
        var inChild2 = await CreateBookAsync(admin, "Sách con 2", child2.Id, pub.Id, [author.Id]);
        await CreateBookAsync(admin, "Sách khác", other.Id, pub.Id, [author.Id]);

        var parentResult = await GetBooksAsync($"categoryId={parent.Id}");
        parentResult.Items.Select(b => b.Id).Should().BeEquivalentTo([inParent.Id, inChild1.Id, inChild2.Id]);

        var childResult = await GetBooksAsync($"categoryId={child1.Id}");
        childResult.Items.Select(b => b.Id).Should().Equal(inChild1.Id);
    }

    [Fact]
    public async Task FilterByAuthorPublisherInStockAndMinRating()
    {
        var admin = await LoginAsAdminAsync();
        var cat = await CreateCategoryAsync(admin, "Kỹ năng");
        var pub1 = await CreatePublisherAsync(admin, "NXB 1");
        var pub2 = await CreatePublisherAsync(admin, "NXB 2");
        var a1 = await CreateAuthorAsync(admin, "Tác giả 1");
        var a2 = await CreateAuthorAsync(admin, "Tác giả 2");

        var b1 = await CreateBookAsync(admin, "Sách 1", cat.Id, pub1.Id, [a1.Id], stock: 5);
        var b2 = await CreateBookAsync(admin, "Sách 2", cat.Id, pub1.Id, [a1.Id, a2.Id], stock: 0);
        var b3 = await CreateBookAsync(admin, "Sách 3", cat.Id, pub2.Id, [a2.Id], stock: 3);

        await SetStatsAsync(b1.Id, 4.5m, 10, 20);
        await SetStatsAsync(b2.Id, 3.8m, 5, 50);
        await SetStatsAsync(b3.Id, 4.0m, 2, 10);

        (await GetBooksAsync($"authorId={a2.Id}")).Items.Select(b => b.Id).Should().BeEquivalentTo([b2.Id, b3.Id]);
        (await GetBooksAsync($"publisherId={pub1.Id}")).Items.Select(b => b.Id).Should().BeEquivalentTo([b1.Id, b2.Id]);
        (await GetBooksAsync("inStock=true")).Items.Select(b => b.Id).Should().BeEquivalentTo([b1.Id, b3.Id]);
        (await GetBooksAsync("inStock=false")).Items.Select(b => b.Id).Should().Equal(b2.Id);
        (await GetBooksAsync("minRating=4.0")).Items.Select(b => b.Id).Should().BeEquivalentTo([b1.Id, b3.Id]);
    }

    [Fact]
    public async Task InStockFilter_TreatsDiscontinuedBookAsNotInStock()
    {
        var admin = await LoginAsAdminAsync();
        var cat = await CreateCategoryAsync(admin, "Văn học");
        var pub = await CreatePublisherAsync(admin, "NXB Văn học");
        var author = await CreateAuthorAsync(admin, "Tác giả");

        var available = await CreateBookAsync(admin, "Còn bán", cat.Id, pub.Id, [author.Id], stock: 5);
        var soldOut = await CreateBookAsync(admin, "Hết hàng", cat.Id, pub.Id, [author.Id], stock: 0);
        var discontinued = await CreateBookAsync(admin, "Ngừng kinh doanh", cat.Id, pub.Id, [author.Id], stock: 7, isDiscontinued: true);

        (await GetBooksAsync("inStock=true")).Items.Select(b => b.Id).Should().Equal(available.Id);
        (await GetBooksAsync("inStock=false")).Items.Select(b => b.Id)
            .Should().BeEquivalentTo([soldOut.Id, discontinued.Id]);
        (await GetBooksAsync()).Items.Select(b => b.Id)
            .Should().BeEquivalentTo([available.Id, soldOut.Id, discontinued.Id]);
    }

    [Fact]
    public async Task FilterAndSortByPrice_UsesSellingPrice()
    {
        var admin = await LoginAsAdminAsync();
        var cat = await CreateCategoryAsync(admin, "Kinh tế");
        var pub = await CreatePublisherAsync(admin, "NXB Lao Động");
        var author = await CreateAuthorAsync(admin, "Tác giả Kinh tế");

        // SellingPrice = 60_000 (dù Price gốc là 150_000)
        var discountedLow = await CreateBookAsync(admin, "Giảm sâu", cat.Id, pub.Id, [author.Id], price: 150_000, discountPrice: 60_000);
        // SellingPrice = 80_000
        var plainMid = await CreateBookAsync(admin, "Giá vừa", cat.Id, pub.Id, [author.Id], price: 80_000);
        // SellingPrice = 95_000
        var discountedHigh = await CreateBookAsync(admin, "Giảm nhẹ", cat.Id, pub.Id, [author.Id], price: 120_000, discountPrice: 95_000);

        var range = await GetBooksAsync("minPrice=70000&maxPrice=90000");
        range.Items.Select(b => b.Id).Should().Equal(plainMid.Id);

        var asc = await GetBooksAsync("sortBy=price_asc");
        asc.Items.Select(b => b.Id).Should().Equal(discountedLow.Id, plainMid.Id, discountedHigh.Id);

        var desc = await GetBooksAsync("sortBy=price_desc");
        desc.Items.Select(b => b.Id).Should().Equal(discountedHigh.Id, plainMid.Id, discountedLow.Id);
    }

    [Fact]
    public async Task SortBy_NewestBestsellingAndRating()
    {
        var admin = await LoginAsAdminAsync();
        var cat = await CreateCategoryAsync(admin, "Khoa học");
        var pub = await CreatePublisherAsync(admin, "NXB Khoa học");
        var author = await CreateAuthorAsync(admin, "Tác giả Khoa học");

        var first = await CreateBookAsync(admin, "Cũ nhất", cat.Id, pub.Id, [author.Id]);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(5);
        var second = await CreateBookAsync(admin, "Giữa", cat.Id, pub.Id, [author.Id]);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(5);
        var third = await CreateBookAsync(admin, "Mới nhất", cat.Id, pub.Id, [author.Id]);

        await SetStatsAsync(first.Id, 4.8m, 20, 100);
        await SetStatsAsync(second.Id, 4.8m, 5, 300);
        await SetStatsAsync(third.Id, 3.5m, 10, 200);

        (await GetBooksAsync()).Items.Select(b => b.Id).Should().Equal(third.Id, second.Id, first.Id);
        (await GetBooksAsync("sortBy=newest")).Items.Select(b => b.Id).Should().Equal(third.Id, second.Id, first.Id);
        (await GetBooksAsync("sortBy=bestselling")).Items.Select(b => b.Id).Should().Equal(second.Id, third.Id, first.Id);
        (await GetBooksAsync("sortBy=rating")).Items.Select(b => b.Id).Should().Equal(first.Id, second.Id, third.Id);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("minPrice=-1")]
    [InlineData("minPrice=100000&maxPrice=50000")]
    [InlineData("minRating=-0.1")]
    [InlineData("minRating=5.1")]
    [InlineData("sortBy=unknown")]
    public async Task InvalidQuery_Returns400ProblemDetails(string queryString)
    {
        var response = await SendAsync(HttpMethod.Get, $"{PublicUrl}?{queryString}");
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PublicList_PaginatesCorrectly()
    {
        var admin = await LoginAsAdminAsync();
        var cat = await CreateCategoryAsync(admin, "Thiếu nhi");
        var pub = await CreatePublisherAsync(admin, "NXB Kim Đồng");
        var author = await CreateAuthorAsync(admin, "Tác giả");

        for (var i = 1; i <= 5; i++)
        {
            Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
            await CreateBookAsync(admin, $"Truyện {i}", cat.Id, pub.Id, [author.Id]);
        }

        var page2 = await GetBooksAsync("page=2&pageSize=2");

        page2.Page.Should().Be(2);
        page2.PageSize.Should().Be(2);
        page2.TotalCount.Should().Be(5);
        page2.TotalPages.Should().Be(3);
        page2.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task PublicList_ExecutesConstantQueryCountWithoutNPlusOne()
    {
        var admin = await LoginAsAdminAsync();
        var cat = await CreateCategoryAsync(admin, "Công nghệ");
        var pub = await CreatePublisherAsync(admin, "NXB Bách Khoa");
        var a1 = await CreateAuthorAsync(admin, "Tác giả Một");
        var a2 = await CreateAuthorAsync(admin, "Tác giả Hai");

        // Có đủ search + category + sort để query phức tạp nhất vẫn không phát sinh N+1.
        const string queryString = "page=1&pageSize=50&search=Lập trình&sortBy=rating";

        var counter = new SqlCommandCounter();
        using var instrumentedFactory = new BookStoreApiFactory(Db.Database.GetConnectionString()!)
            .WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                // Interceptor đếm mọi câu SQL của app, nên tắt các worker nền để chỉ đếm câu của request.
                services.RemoveAll<IHostedService>();
                var descriptor = services.Single(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
                services.Remove(descriptor);
                services.AddDbContext<AppDbContext>(options =>
                    options.UseNpgsql(Db.Database.GetConnectionString()!)
                        .AddInterceptors(counter));
            }));
        using var client = instrumentedFactory.CreateClient();

        async Task<(int SqlCount, int Items)> MeasureAsync()
        {
            counter.Reset();
            var response = await client.GetAsync($"{PublicUrl}?{queryString}&categoryId={cat.Id}");
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var result = (await response.Content.ReadFromJsonAsync<PagedResult<BookListItemResponse>>())!;
            result.Items.Should().OnlyContain(b => b.Authors.Count == 2);
            return (counter.Count, result.Items.Count);
        }

        for (var i = 1; i <= 4; i++)
            await CreateBookAsync(admin, $"Lập trình {i}", cat.Id, pub.Id, [a1.Id, a2.Id]);
        var small = await MeasureAsync();

        for (var i = 5; i <= 8; i++)
            await CreateBookAsync(admin, $"Lập trình {i}", cat.Id, pub.Id, [a1.Id, a2.Id]);
        var large = await MeasureAsync();

        small.Items.Should().Be(4);
        large.Items.Should().Be(8);
        // Đúng 2 câu: một COUNT cho phân trang và một SELECT (projection + tác giả), không phụ thuộc số sách.
        small.SqlCount.Should().Be(2);
        large.SqlCount.Should().Be(small.SqlCount);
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
