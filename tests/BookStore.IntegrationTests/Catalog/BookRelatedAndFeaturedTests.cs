using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Catalog.Authors;
using BookStore.Application.Catalog.Books;
using BookStore.Application.Catalog.Categories;
using BookStore.Application.Catalog.Publishers;
using BookStore.Application.Common.Models;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Catalog;

[Collection(PostgresCollection.Name)]
public class BookRelatedAndFeaturedTests(PostgresFixture postgres) : CatalogApiTestBase(postgres)
{
    private const string PublicUrl = "/api/v1/books";
    private const string AdminUrl = "/api/v1/admin/books";

    private async Task<T> PostAsync<T>(string url, string token, object body)
    {
        var response = await SendAsync(HttpMethod.Post, url, token, body);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private Task<CategoryResponse> CreateCategoryAsync(string admin, string name) =>
        PostAsync<CategoryResponse>("/api/v1/admin/categories", admin, new CategoryRequest(name));

    private Task<PublisherResponse> CreatePublisherAsync(string admin, string name) =>
        PostAsync<PublisherResponse>("/api/v1/admin/publishers", admin, new PublisherRequest(name));

    private Task<AuthorResponse> CreateAuthorAsync(string admin, string name) =>
        PostAsync<AuthorResponse>("/api/v1/admin/authors", admin, new AuthorRequest(name));

    private Task<BookDetailResponse> CreateBookAsync(
        string admin,
        string title,
        Guid categoryId,
        Guid publisherId,
        IReadOnlyList<Guid> authorIds,
        decimal price = 100_000,
        decimal? discountPrice = null,
        bool isDiscontinued = false) =>
        PostAsync<BookDetailResponse>(AdminUrl, admin, new BookRequest(
            title, null, null, "Mô tả", price, discountPrice, 10, 2024, 200,
            categoryId, publisherId, authorIds, isDiscontinued));

    private async Task SetStatsAsync(Guid bookId, decimal averageRating, int soldCount)
    {
        var book = await Db.Books.SingleAsync(b => b.Id == bookId);
        Db.Entry(book).Property(b => b.AverageRating).CurrentValue = averageRating;
        Db.Entry(book).Property(b => b.SoldCount).CurrentValue = soldCount;
        await Db.SaveChangesAsync();
    }

    [Fact]
    public async Task GetRelated_ReturnsSameCategoryBooks_ExcludesSelfAndDeleted_DeterministicOrderAndLimit()
    {
        var admin = await LoginAsAdminAsync();
        var cat1 = await CreateCategoryAsync(admin, "Văn học");
        var cat2 = await CreateCategoryAsync(admin, "Khoa học");
        var pub = await CreatePublisherAsync(admin, "NXB Trẻ");
        var author = await CreateAuthorAsync(admin, "Tác giả");

        var target = await CreateBookAsync(admin, "Sách gốc", cat1.Id, pub.Id, [author.Id]);
        var deleted = await CreateBookAsync(admin, "Sách đã xóa", cat1.Id, pub.Id, [author.Id]);
        var otherCat = await CreateBookAsync(admin, "Sách danh mục khác", cat2.Id, pub.Id, [author.Id]);
        await SetStatsAsync(deleted.Id, 5m, 999);
        await SetStatsAsync(otherCat.Id, 5m, 999);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{deleted.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var sameCatBooks = new List<BookDetailResponse>();
        for (var i = 1; i <= 10; i++)
        {
            Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
            var isDiscontinued = i == 10;
            var book = await CreateBookAsync(
                admin,
                $"Liên quan {i}",
                cat1.Id,
                pub.Id,
                [author.Id],
                price: 120_000,
                discountPrice: i == 10 ? 80_000 : null,
                isDiscontinued: isDiscontinued);
            await SetStatsAsync(book.Id, averageRating: 4m, soldCount: i * 10);
            sameCatBooks.Add(book);
        }

        // Mặc định trả tối đa 8 cuốn, sắp xếp SoldCount giảm dần (i = 10..3), không có target, deleted hay cat2.
        var defaultResp = await SendAsync(HttpMethod.Get, $"{PublicUrl}/{target.Id}/related");
        defaultResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var defaultItems = (await defaultResp.Content.ReadFromJsonAsync<IReadOnlyList<BookListItemResponse>>())!;

        var expectedTop8 = sameCatBooks.AsEnumerable().Reverse().Select(b => b.Id).Take(8).ToArray();
        defaultItems.Select(b => b.Id).Should().Equal(expectedTop8);
        defaultItems.Should().NotContain(b => b.Id == target.Id || b.Id == deleted.Id || b.Id == otherCat.Id);
        defaultItems[0].IsDiscontinued.Should().BeTrue();
        defaultItems[0].SellingPrice.Should().Be(80_000);

        var limitedResp = await SendAsync(HttpMethod.Get, $"{PublicUrl}/{target.Id}/related?limit=3");
        limitedResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var limitedItems = (await limitedResp.Content.ReadFromJsonAsync<IReadOnlyList<BookListItemResponse>>())!;
        limitedItems.Select(b => b.Id).Should().Equal(expectedTop8.Take(3));
    }

    [Fact]
    public async Task GetRelated_NonExistentOrDeletedBook_Returns404()
    {
        var admin = await LoginAsAdminAsync();
        var cat = await CreateCategoryAsync(admin, "Kỹ năng");
        var pub = await CreatePublisherAsync(admin, "NXB Lao Động");
        var author = await CreateAuthorAsync(admin, "Tác giả");
        var deleted = await CreateBookAsync(admin, "Đã xóa", cat.Id, pub.Id, [author.Id]);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{deleted.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await SendAsync(HttpMethod.Get, $"{PublicUrl}/{Guid.NewGuid()}/related"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Get, $"{PublicUrl}/{deleted.Id}/related"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("limit=0")]
    [InlineData("limit=-1")]
    [InlineData("limit=101")]
    public async Task GetRelated_InvalidLimit_Returns400(string query) =>
        (await SendAsync(HttpMethod.Get, $"{PublicUrl}/{Guid.NewGuid()}/related?{query}"))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [Fact]
    public async Task GetBestSellersAndNewest_RespectOrderingSellingPriceDeletedAndDiscontinued()
    {
        var admin = await LoginAsAdminAsync();
        var cat = await CreateCategoryAsync(admin, "Kinh tế");
        var pub = await CreatePublisherAsync(admin, "NXB Trẻ");
        var author = await CreateAuthorAsync(admin, "Tác giả");

        var olderTie = await CreateBookAsync(admin, "Đồng lượt bán - cũ", cat.Id, pub.Id, [author.Id], price: 100_000);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(5);
        var newerTie = await CreateBookAsync(admin, "Đồng lượt bán - mới", cat.Id, pub.Id, [author.Id], price: 100_000, discountPrice: 70_000, isDiscontinued: true);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(5);
        var topSeller = await CreateBookAsync(admin, "Bán chạy nhất", cat.Id, pub.Id, [author.Id], price: 90_000);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(5);
        var deleted = await CreateBookAsync(admin, "Đã xóa", cat.Id, pub.Id, [author.Id]);

        await SetStatsAsync(olderTie.Id, 4m, 50);
        await SetStatsAsync(newerTie.Id, 4m, 50);
        await SetStatsAsync(topSeller.Id, 4m, 200);
        await SetStatsAsync(deleted.Id, 5m, 500);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{deleted.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var bestSellers = (await (await SendAsync(HttpMethod.Get, $"{PublicUrl}/best-sellers"))
            .Content.ReadFromJsonAsync<PagedResult<BookListItemResponse>>())!;
        bestSellers.Items.Select(b => b.Id).Should().Equal(topSeller.Id, newerTie.Id, olderTie.Id);
        bestSellers.Items[1].SellingPrice.Should().Be(70_000);
        bestSellers.Items[1].IsDiscontinued.Should().BeTrue();

        var newest = (await (await SendAsync(HttpMethod.Get, $"{PublicUrl}/newest"))
            .Content.ReadFromJsonAsync<PagedResult<BookListItemResponse>>())!;
        newest.Items.Select(b => b.Id).Should().Equal(topSeller.Id, newerTie.Id, olderTie.Id);

        var pagedNewest = (await (await SendAsync(HttpMethod.Get, $"{PublicUrl}/newest?page=2&pageSize=2"))
            .Content.ReadFromJsonAsync<PagedResult<BookListItemResponse>>())!;
        pagedNewest.TotalCount.Should().Be(3);
        pagedNewest.TotalPages.Should().Be(2);
        pagedNewest.Items.Select(b => b.Id).Should().Equal(olderTie.Id);
    }

    [Theory]
    [InlineData("best-sellers?page=0")]
    [InlineData("best-sellers?pageSize=0")]
    [InlineData("best-sellers?pageSize=101")]
    [InlineData("newest?page=0")]
    [InlineData("newest?pageSize=0")]
    [InlineData("newest?pageSize=101")]
    public async Task FeaturedLists_InvalidPaging_Returns400(string path) =>
        (await SendAsync(HttpMethod.Get, $"{PublicUrl}/{path}"))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
}
