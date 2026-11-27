using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Catalog.Categories;
using BookStore.Application.Common.Models;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;

namespace BookStore.IntegrationTests.Catalog;

[Collection(PostgresCollection.Name)]
public class CategoryTests(PostgresFixture postgres) : CatalogApiTestBase(postgres)
{
    private const string PublicUrl = "/api/v1/categories";
    private const string AdminUrl = "/api/v1/admin/categories";

    [Fact]
    public async Task AdminEndpoints_WithoutToken_Return401()
    {
        var id = Guid.NewGuid();
        (await SendAsync(HttpMethod.Get, AdminUrl)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Get, $"{AdminUrl}/{id}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Post, AdminUrl, body: new CategoryRequest("Văn học"))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{id}", body: new CategoryRequest("Văn học"))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{id}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoints_AsCustomer_Return403()
    {
        var customer = await SignUpCustomerAsync();
        var id = Guid.NewGuid();

        (await SendAsync(HttpMethod.Get, AdminUrl, customer)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Get, $"{AdminUrl}/{id}", customer)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Post, AdminUrl, customer, new CategoryRequest("Văn học"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{id}", customer, new CategoryRequest("Văn học"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{id}", customer)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Create_AsAdmin_Returns201WithLocationThatResolves()
    {
        var admin = await LoginAsAdminAsync();

        var response = await SendAsync(HttpMethod.Post, AdminUrl, admin, new CategoryRequest("Đời sống & Văn học"));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await response.Content.ReadFromJsonAsync<CategoryResponse>())!;
        created.Name.Should().Be("Đời sống & Văn học");
        created.Slug.Should().Be("doi-song-van-hoc");
        created.ParentId.Should().BeNull();
        response.Headers.Location!.ToString().Should().EndWith($"{AdminUrl}/{created.Id}");

        var fetched = await SendAsync(HttpMethod.Get, response.Headers.Location.ToString(), admin);
        fetched.StatusCode.Should().Be(HttpStatusCode.OK);
        (await fetched.Content.ReadFromJsonAsync<CategoryResponse>())!.Id.Should().Be(created.Id);
    }

    [Fact]
    public async Task Create_DuplicateSlugOrName_Returns409()
    {
        var admin = await LoginAsAdminAsync();
        (await SendAsync(HttpMethod.Post, AdminUrl, admin, new CategoryRequest("Văn học", "van-hoc")))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        (await SendAsync(HttpMethod.Post, AdminUrl, admin, new CategoryRequest("Sách Văn học", "Van-Hoc")))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await SendAsync(HttpMethod.Post, AdminUrl, admin, new CategoryRequest("văn học", "van-hoc-2")))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Create_Level2Allowed_Level3RejectedWith422()
    {
        var admin = await LoginAsAdminAsync();
        var root = await (await SendAsync(HttpMethod.Post, AdminUrl, admin, new CategoryRequest("Sách")))
            .Content.ReadFromJsonAsync<CategoryResponse>();
        var childResp = await SendAsync(HttpMethod.Post, AdminUrl, admin, new CategoryRequest("Tiểu thuyết", ParentId: root!.Id));
        childResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var child = (await childResp.Content.ReadFromJsonAsync<CategoryResponse>())!;
        child.ParentId.Should().Be(root.Id);

        var level3Resp = await SendAsync(HttpMethod.Post, AdminUrl, admin, new CategoryRequest("Trinh thám", ParentId: child.Id));

        level3Resp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Create_UnknownParent_Returns404()
    {
        var admin = await LoginAsAdminAsync();

        var response = await SendAsync(HttpMethod.Post, AdminUrl, admin, new CategoryRequest("Con", ParentId: Guid.NewGuid()));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Update_EnforcesHierarchyAndUniqueness()
    {
        var admin = await LoginAsAdminAsync();
        var root1 = (await (await SendAsync(HttpMethod.Post, AdminUrl, admin, new CategoryRequest("Gốc 1", "goc-1")))
            .Content.ReadFromJsonAsync<CategoryResponse>())!;
        var root2 = (await (await SendAsync(HttpMethod.Post, AdminUrl, admin, new CategoryRequest("Gốc 2", "goc-2")))
            .Content.ReadFromJsonAsync<CategoryResponse>())!;
        var child = (await (await SendAsync(HttpMethod.Post, AdminUrl, admin, new CategoryRequest("Con 1", "con-1", root1.Id)))
            .Content.ReadFromJsonAsync<CategoryResponse>())!;

        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{root1.Id}", admin, new CategoryRequest("Gốc 1", "goc-1", root1.Id)))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // Gốc 1 đang có Con 1 nên không thể trở thành danh mục con của Gốc 2 (sẽ làm Con 1 thành cấp 3).
        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{root1.Id}", admin, new CategoryRequest("Gốc 1", "goc-1", root2.Id)))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{root2.Id}", admin, new CategoryRequest("Gốc 2", "con-1")))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);

        Clock.UtcNow = Clock.UtcNow.AddMinutes(2);
        var updatedResp = await SendAsync(HttpMethod.Put, $"{AdminUrl}/{child.Id}", admin,
            new CategoryRequest("Con 1 mới", "con-1-moi", root2.Id));
        updatedResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = (await updatedResp.Content.ReadFromJsonAsync<CategoryResponse>())!;
        updated.Name.Should().Be("Con 1 mới");
        updated.Slug.Should().Be("con-1-moi");
        updated.ParentId.Should().Be(root2.Id);
        updated.UpdatedAt.Should().BeAfter(updated.CreatedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task Update_BlankSlug_KeepsExistingSlug(string? blankSlug)
    {
        var admin = await LoginAsAdminAsync();
        var created = (await (await SendAsync(HttpMethod.Post, AdminUrl, admin, new CategoryRequest("Tiểu thuyết", "tieu-thuyet")))
            .Content.ReadFromJsonAsync<CategoryResponse>())!;

        var response = await SendAsync(HttpMethod.Put, $"{AdminUrl}/{created.Id}", admin,
            new CategoryRequest("Tiểu thuyết hiện đại", blankSlug));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = (await response.Content.ReadFromJsonAsync<CategoryResponse>())!;
        updated.Name.Should().Be("Tiểu thuyết hiện đại");
        updated.Slug.Should().Be("tieu-thuyet");
    }

    [Fact]
    public async Task Update_ExplicitSlug_ChangesSlugAndCollisionReturns409()
    {
        var admin = await LoginAsAdminAsync();
        var first = (await (await SendAsync(HttpMethod.Post, AdminUrl, admin, new CategoryRequest("Thiếu nhi", "thieu-nhi")))
            .Content.ReadFromJsonAsync<CategoryResponse>())!;
        await SendAsync(HttpMethod.Post, AdminUrl, admin, new CategoryRequest("Kinh tế", "kinh-te"));

        var response = await SendAsync(HttpMethod.Put, $"{AdminUrl}/{first.Id}", admin,
            new CategoryRequest("Thiếu nhi", " Truyen-Tre "));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<CategoryResponse>())!.Slug.Should().Be("truyen-tre");

        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{first.Id}", admin, new CategoryRequest("Thiếu nhi", "kinh-te")))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Delete_CategoryWithChildren_Returns409_LeafCategory_Returns204()
    {
        var admin = await LoginAsAdminAsync();
        var root = (await (await SendAsync(HttpMethod.Post, AdminUrl, admin, new CategoryRequest("Gốc")))
            .Content.ReadFromJsonAsync<CategoryResponse>())!;
        var child = (await (await SendAsync(HttpMethod.Post, AdminUrl, admin, new CategoryRequest("Con", ParentId: root.Id)))
            .Content.ReadFromJsonAsync<CategoryResponse>())!;

        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{root.Id}", admin))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{child.Id}", admin))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{root.Id}", admin))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{root.Id}", admin))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PublicListAndGet_ArePaginatedAndFilterable()
    {
        var admin = await LoginAsAdminAsync();
        foreach (var name in new[] { "Kinh tế", "Khoa học", "Lịch sử", "Nghệ thuật", "Thiếu nhi" })
            (await SendAsync(HttpMethod.Post, AdminUrl, admin, new CategoryRequest(name))).EnsureSuccessStatusCode();

        var defaultPage = await (await SendAsync(HttpMethod.Get, PublicUrl))
            .Content.ReadFromJsonAsync<PagedResult<CategoryResponse>>();
        defaultPage!.Page.Should().Be(1);
        defaultPage.PageSize.Should().Be(20);
        defaultPage.TotalCount.Should().Be(5);
        defaultPage.Items.Select(c => c.Name).Should().BeInAscendingOrder();

        var page2 = await (await SendAsync(HttpMethod.Get, $"{PublicUrl}?page=2&pageSize=2"))
            .Content.ReadFromJsonAsync<PagedResult<CategoryResponse>>();
        page2!.Items.Should().HaveCount(2);
        page2.TotalPages.Should().Be(3);

        var search = await (await SendAsync(HttpMethod.Get, $"{PublicUrl}?search=khoa"))
            .Content.ReadFromJsonAsync<PagedResult<CategoryResponse>>();
        search!.Items.Should().ContainSingle().Which.Name.Should().Be("Khoa học");

        var firstId = defaultPage.Items[0].Id;
        (await SendAsync(HttpMethod.Get, $"{PublicUrl}/{firstId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await SendAsync(HttpMethod.Get, $"{PublicUrl}/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    public async Task PublicList_OutOfBounds_Returns400(string query) =>
        (await SendAsync(HttpMethod.Get, $"{PublicUrl}?{query}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
}
