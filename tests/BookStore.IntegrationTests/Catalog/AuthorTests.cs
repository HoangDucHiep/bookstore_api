using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Catalog.Authors;
using BookStore.Application.Common.Models;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;

namespace BookStore.IntegrationTests.Catalog;

[Collection(PostgresCollection.Name)]
public class AuthorTests(PostgresFixture postgres) : CatalogApiTestBase(postgres)
{
    private const string PublicUrl = "/api/v1/authors";
    private const string AdminUrl = "/api/v1/admin/authors";

    [Fact]
    public async Task AdminEndpoints_WithoutToken_Return401()
    {
        var id = Guid.NewGuid();
        (await SendAsync(HttpMethod.Get, AdminUrl)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Get, $"{AdminUrl}/{id}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Post, AdminUrl, body: new AuthorRequest("Nguyễn Nhật Ánh"))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{id}", body: new AuthorRequest("Nguyễn Nhật Ánh"))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{id}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoints_AsCustomer_Return403()
    {
        var customer = await SignUpCustomerAsync();
        var id = Guid.NewGuid();

        (await SendAsync(HttpMethod.Get, AdminUrl, customer)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Get, $"{AdminUrl}/{id}", customer)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Post, AdminUrl, customer, new AuthorRequest("Nguyễn Nhật Ánh"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{id}", customer, new AuthorRequest("Nguyễn Nhật Ánh"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{id}", customer)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Create_AsAdmin_Returns201WithLocationThatResolves()
    {
        var admin = await LoginAsAdminAsync();

        var response = await SendAsync(HttpMethod.Post, AdminUrl, admin,
            new AuthorRequest("Nguyễn Nhật Ánh", "Nhà văn thiếu nhi"));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await response.Content.ReadFromJsonAsync<AuthorResponse>())!;
        created.Name.Should().Be("Nguyễn Nhật Ánh");
        created.Bio.Should().Be("Nhà văn thiếu nhi");
        response.Headers.Location!.ToString().Should().EndWith($"{AdminUrl}/{created.Id}");

        var fetched = await SendAsync(HttpMethod.Get, response.Headers.Location.ToString(), admin);
        fetched.StatusCode.Should().Be(HttpStatusCode.OK);
        (await fetched.Content.ReadFromJsonAsync<AuthorResponse>())!.Id.Should().Be(created.Id);
    }

    [Fact]
    public async Task Create_DuplicateNameCaseInsensitive_Returns409()
    {
        var admin = await LoginAsAdminAsync();
        (await SendAsync(HttpMethod.Post, AdminUrl, admin, new AuthorRequest("Nguyễn Nhật Ánh")))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        (await SendAsync(HttpMethod.Post, AdminUrl, admin, new AuthorRequest("nguyễn nhật ánh")))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Create_InvalidRequest_Returns400()
    {
        var admin = await LoginAsAdminAsync();

        (await SendAsync(HttpMethod.Post, AdminUrl, admin, new AuthorRequest("")))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Update_AndDelete_WorkAsExpected()
    {
        var admin = await LoginAsAdminAsync();
        var first = (await (await SendAsync(HttpMethod.Post, AdminUrl, admin, new AuthorRequest("Nam Cao", "Hiện thực")))
            .Content.ReadFromJsonAsync<AuthorResponse>())!;
        await SendAsync(HttpMethod.Post, AdminUrl, admin, new AuthorRequest("Ngô Tất Tố"));

        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{first.Id}", admin, new AuthorRequest("ngô tất tố")))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);

        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
        var updatedResp = await SendAsync(HttpMethod.Put, $"{AdminUrl}/{first.Id}", admin,
            new AuthorRequest("Nam Cao (mới)", "   "));
        updatedResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = (await updatedResp.Content.ReadFromJsonAsync<AuthorResponse>())!;
        updated.Name.Should().Be("Nam Cao (mới)");
        updated.Bio.Should().BeNull();
        updated.UpdatedAt.Should().BeAfter(updated.CreatedAt);

        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{first.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{first.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{Guid.NewGuid()}", admin, new AuthorRequest("Ai đó")))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PublicListAndGet_ArePaginatedAndFilterable()
    {
        var admin = await LoginAsAdminAsync();
        foreach (var name in new[] { "Tô Hoài", "Nam Cao", "Xuân Quỳnh", "Huy Cận", "Thạch Lam" })
            (await SendAsync(HttpMethod.Post, AdminUrl, admin, new AuthorRequest(name))).EnsureSuccessStatusCode();

        var defaultPage = await (await SendAsync(HttpMethod.Get, PublicUrl))
            .Content.ReadFromJsonAsync<PagedResult<AuthorResponse>>();
        defaultPage!.Page.Should().Be(1);
        defaultPage.PageSize.Should().Be(20);
        defaultPage.TotalCount.Should().Be(5);
        defaultPage.Items.Select(a => a.Name).Should().BeInAscendingOrder();

        var page2 = await (await SendAsync(HttpMethod.Get, $"{PublicUrl}?page=2&pageSize=2"))
            .Content.ReadFromJsonAsync<PagedResult<AuthorResponse>>();
        page2!.Items.Should().HaveCount(2);

        var search = await (await SendAsync(HttpMethod.Get, $"{PublicUrl}?search=hoài"))
            .Content.ReadFromJsonAsync<PagedResult<AuthorResponse>>();
        search!.Items.Should().ContainSingle().Which.Name.Should().Be("Tô Hoài");

        (await SendAsync(HttpMethod.Get, $"{PublicUrl}/{defaultPage.Items[0].Id}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await SendAsync(HttpMethod.Get, $"{PublicUrl}/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    public async Task PublicList_OutOfBounds_Returns400(string query) =>
        (await SendAsync(HttpMethod.Get, $"{PublicUrl}?{query}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
}
