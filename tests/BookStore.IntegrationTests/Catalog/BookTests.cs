using System.Data.Common;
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
using Npgsql;

namespace BookStore.IntegrationTests.Catalog;

[Collection(PostgresCollection.Name)]
public class BookTests(PostgresFixture postgres) : CatalogApiTestBase(postgres)
{
    private const string PublicUrl = "/api/v1/books";
    private const string AdminUrl = "/api/v1/admin/books";

    private sealed record Refs(Guid CategoryId, Guid PublisherId, Guid AuthorId, Guid SecondAuthorId);

    private async Task<T> PostAsync<T>(string url, string token, object body)
    {
        var response = await SendAsync(HttpMethod.Post, url, token, body);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private async Task<Refs> CreateRefsAsync(string admin)
    {
        var category = await PostAsync<CategoryResponse>("/api/v1/admin/categories", admin, new CategoryRequest("Văn học"));
        var publisher = await PostAsync<PublisherResponse>("/api/v1/admin/publishers", admin, new PublisherRequest("NXB Trẻ"));
        var a1 = await PostAsync<AuthorResponse>("/api/v1/admin/authors", admin, new AuthorRequest("Nguyễn Nhật Ánh"));
        var a2 = await PostAsync<AuthorResponse>("/api/v1/admin/authors", admin, new AuthorRequest("Tô Hoài"));
        return new Refs(category.Id, publisher.Id, a1.Id, a2.Id);
    }

    private static BookRequest Request(Refs refs, string title = "Dế Mèn Phiêu Lưu Ký", decimal price = 100_000,
        decimal? discount = null, string? isbn = null, bool discontinued = false, IReadOnlyList<Guid>? authors = null) =>
        new(title, null, isbn, "Mô tả", price, discount, 10, 2020, 200, refs.CategoryId, refs.PublisherId,
            authors ?? [refs.AuthorId], discontinued);

    private Task<BookDetailResponse> CreateBookAsync(string admin, BookRequest request) =>
        PostAsync<BookDetailResponse>(AdminUrl, admin, request);

    [Fact]
    public async Task AdminEndpoints_WithoutToken_Return401()
    {
        var id = Guid.NewGuid();
        (await SendAsync(HttpMethod.Get, AdminUrl)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Get, $"{AdminUrl}/{id}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{id}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoints_AsCustomer_Return403()
    {
        var customer = await SignUpCustomerAsync();
        var refs = new Refs(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var id = Guid.NewGuid();

        (await SendAsync(HttpMethod.Get, AdminUrl, customer)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Get, $"{AdminUrl}/{id}", customer)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Post, AdminUrl, customer, Request(refs))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{id}", customer, Request(refs))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{id}", customer)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Create_AsAdmin_Returns201WithLocationAndMultipleAuthors()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);

        var response = await SendAsync(HttpMethod.Post, AdminUrl, admin,
            Request(refs, isbn: "978-604-1-00000-0", authors: [refs.AuthorId, refs.SecondAuthorId]));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await response.Content.ReadFromJsonAsync<BookDetailResponse>())!;
        response.Headers.Location!.ToString().Should().EndWith($"{AdminUrl}/{created.Id}");
        created.Slug.Should().Be("de-men-phieu-luu-ky");
        created.Isbn.Should().Be("9786041000000");
        created.Authors.Select(a => a.Name).Should().Equal("Nguyễn Nhật Ánh", "Tô Hoài");
        created.Category.Name.Should().Be("Văn học");
        created.Publisher.Name.Should().Be("NXB Trẻ");
        created.AverageRating.Should().Be(0);
        created.ReviewCount.Should().Be(0);
        created.SoldCount.Should().Be(0);

        (await SendAsync(HttpMethod.Get, response.Headers.Location.ToString(), admin)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task PublicDetail_SellingPrice_IsDiscountWhenPresentElsePrice()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var plain = await CreateBookAsync(admin, Request(refs, "Sách thường", price: 100_000));
        var discounted = await CreateBookAsync(admin, Request(refs, "Sách giảm giá", price: 100_000, discount: 75_000));

        var plainDetail = (await (await SendAsync(HttpMethod.Get, $"{PublicUrl}/{plain.Id}"))
            .Content.ReadFromJsonAsync<BookDetailResponse>())!;
        var discountedBySlug = (await (await SendAsync(HttpMethod.Get, $"{PublicUrl}/{discounted.Slug}"))
            .Content.ReadFromJsonAsync<BookDetailResponse>())!;

        plainDetail.SellingPrice.Should().Be(100_000);
        plainDetail.DiscountPrice.Should().BeNull();
        discountedBySlug.SellingPrice.Should().Be(75_000);
        discountedBySlug.Price.Should().Be(100_000);
        discountedBySlug.Authors.Should().ContainSingle();
    }

    [Theory]
    [InlineData(100_000)]
    [InlineData(120_000)]
    public async Task Create_DiscountPriceNotBelowPrice_Returns400(decimal discount)
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);

        (await SendAsync(HttpMethod.Post, AdminUrl, admin, Request(refs, price: 100_000, discount: discount)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Update_DiscountPriceNotBelowPrice_Returns400()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var book = await CreateBookAsync(admin, Request(refs));

        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{book.Id}", admin, Request(refs, price: 50_000, discount: 50_000)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task DeletedBook_IsNotVisible_ByIdSlugOrAdmin()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var book = await CreateBookAsync(admin, Request(refs));

        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{book.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await SendAsync(HttpMethod.Get, $"{PublicUrl}/{book.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Get, $"{PublicUrl}/{book.Slug}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Get, $"{AdminUrl}/{book.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{book.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var list = (await (await SendAsync(HttpMethod.Get, AdminUrl, admin)).Content.ReadFromJsonAsync<PagedResult<BookListItemResponse>>())!;
        list.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task DiscontinuedBook_IsStillVisibleWithFlag()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var book = await CreateBookAsync(admin, Request(refs, discontinued: true));

        var byId = (await (await SendAsync(HttpMethod.Get, $"{PublicUrl}/{book.Id}")).Content.ReadFromJsonAsync<BookDetailResponse>())!;
        var bySlug = await SendAsync(HttpMethod.Get, $"{PublicUrl}/{book.Slug}");

        byId.IsDiscontinued.Should().BeTrue();
        bySlug.StatusCode.Should().Be(HttpStatusCode.OK);
        (await bySlug.Content.ReadFromJsonAsync<BookDetailResponse>())!.IsDiscontinued.Should().BeTrue();
    }

    [Fact]
    public async Task Update_ChangesFieldsAndReplacesAuthors_KeepsSlugWhenBlank()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var book = await CreateBookAsync(admin, Request(refs, authors: [refs.AuthorId, refs.SecondAuthorId]));

        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
        var response = await SendAsync(HttpMethod.Put, $"{AdminUrl}/{book.Id}", admin,
            Request(refs, "Tên mới", price: 90_000, discount: 70_000, authors: [refs.SecondAuthorId]));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = (await response.Content.ReadFromJsonAsync<BookDetailResponse>())!;
        updated.Title.Should().Be("Tên mới");
        updated.Slug.Should().Be(book.Slug);
        updated.SellingPrice.Should().Be(70_000);
        updated.Authors.Select(a => a.Id).Should().Equal(refs.SecondAuthorId);
        updated.UpdatedAt.Should().BeAfter(updated.CreatedAt);
    }

    [Fact]
    public async Task Create_DuplicateSlugOrIsbn_Returns409()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        await CreateBookAsync(admin, Request(refs, isbn: "9786041000000"));

        (await SendAsync(HttpMethod.Post, AdminUrl, admin, Request(refs, isbn: "978-604-1-00000-0", title: "Sách khác")))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await SendAsync(HttpMethod.Post, AdminUrl, admin, Request(refs)))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Create_UnknownCategoryPublisherOrAuthor_Returns404()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);

        (await SendAsync(HttpMethod.Post, AdminUrl, admin, Request(refs) with { CategoryId = Guid.NewGuid() }))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Post, AdminUrl, admin, Request(refs) with { PublisherId = Guid.NewGuid() }))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Post, AdminUrl, admin, Request(refs, authors: [refs.AuthorId, Guid.NewGuid()])))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Create_WithoutAuthors_Returns400()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);

        (await SendAsync(HttpMethod.Post, AdminUrl, admin, Request(refs, authors: [])))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task DeleteReferencedAuthorPublisherCategory_Returns409()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var book = await CreateBookAsync(admin, Request(refs));

        (await SendAsync(HttpMethod.Delete, $"/api/v1/admin/authors/{refs.AuthorId}", admin)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await SendAsync(HttpMethod.Delete, $"/api/v1/admin/publishers/{refs.PublisherId}", admin)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await SendAsync(HttpMethod.Delete, $"/api/v1/admin/categories/{refs.CategoryId}", admin)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        // Sách xóa mềm vẫn giữ tham chiếu (Order/Review cũ cần), nên vẫn chặn xóa.
        await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{book.Id}", admin);
        (await SendAsync(HttpMethod.Delete, $"/api/v1/admin/authors/{refs.AuthorId}", admin)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        // Tác giả chưa gắn sách thì xóa được.
        (await SendAsync(HttpMethod.Delete, $"/api/v1/admin/authors/{refs.SecondAuthorId}", admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Database_RejectsDiscountPriceNotBelowPrice_EvenBypassingDomain()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var created = await CreateBookAsync(admin, Request(refs, price: 100_000, discount: 50_000));

        var book = await Db.Books.SingleAsync(b => b.Id == created.Id);
        Db.Entry(book).Property(b => b.DiscountPrice).CurrentValue = 100_000m;

        var act = () => Db.SaveChangesAsync();

        var ex = await act.Should().ThrowAsync<DbUpdateException>();
        ex.Which.InnerException.Should().BeAssignableTo<DbException>().Which.SqlState.Should().Be("23514");
    }

    [Fact]
    public async Task Stock_SetNegativeViaSql_ViolatesCheckConstraint()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var book = await CreateBookAsync(admin, Request(refs));

        var act = () => Db.Database.ExecuteSqlInterpolatedAsync(
            $"""UPDATE "Books" SET "Stock" = -1 WHERE "Id" = {book.Id}""");

        var ex = await act.Should().ThrowAsync<PostgresException>();
        ex.Which.SqlState.Should().Be("23514");
    }

    [Fact]
    public async Task AdminList_IsPaginated()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        for (var i = 1; i <= 3; i++)
            await CreateBookAsync(admin, Request(refs, $"Sách {i}"));

        var page = (await (await SendAsync(HttpMethod.Get, $"{AdminUrl}?page=2&pageSize=2", admin))
            .Content.ReadFromJsonAsync<PagedResult<BookListItemResponse>>())!;

        page.TotalCount.Should().Be(3);
        page.Items.Should().ContainSingle();
        (await SendAsync(HttpMethod.Get, $"{AdminUrl}?pageSize=101", admin)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
