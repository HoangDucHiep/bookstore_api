using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Catalog.Publishers;
using BookStore.Application.Common.Models;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;

namespace BookStore.IntegrationTests.Catalog;

[Collection(PostgresCollection.Name)]
public class PublisherTests(PostgresFixture postgres) : CatalogApiTestBase(postgres)
{
    private const string PublicUrl = "/api/v1/publishers";
    private const string AdminUrl = "/api/v1/admin/publishers";

    [Fact]
    public async Task AdminEndpoints_WithoutToken_Return401()
    {
        var id = Guid.NewGuid();
        (await SendAsync(HttpMethod.Get, AdminUrl)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Get, $"{AdminUrl}/{id}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Post, AdminUrl, body: new PublisherRequest("NXB Trẻ"))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{id}", body: new PublisherRequest("NXB Trẻ"))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{id}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoints_AsCustomer_Return403()
    {
        var customer = await SignUpCustomerAsync();
        var id = Guid.NewGuid();

        (await SendAsync(HttpMethod.Get, AdminUrl, customer)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Get, $"{AdminUrl}/{id}", customer)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Post, AdminUrl, customer, new PublisherRequest("NXB Trẻ"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{id}", customer, new PublisherRequest("NXB Trẻ"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{id}", customer)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Create_AsAdmin_Returns201WithLocationThatResolves()
    {
        var admin = await LoginAsAdminAsync();

        var response = await SendAsync(HttpMethod.Post, AdminUrl, admin, new PublisherRequest("NXB Trẻ"));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await response.Content.ReadFromJsonAsync<PublisherResponse>())!;
        created.Name.Should().Be("NXB Trẻ");
        response.Headers.Location!.ToString().Should().EndWith($"{AdminUrl}/{created.Id}");

        var fetched = await SendAsync(HttpMethod.Get, response.Headers.Location.ToString(), admin);
        fetched.StatusCode.Should().Be(HttpStatusCode.OK);
        (await fetched.Content.ReadFromJsonAsync<PublisherResponse>())!.Id.Should().Be(created.Id);
    }

    [Fact]
    public async Task Create_DuplicateNameCaseInsensitive_Returns409()
    {
        var admin = await LoginAsAdminAsync();
        (await SendAsync(HttpMethod.Post, AdminUrl, admin, new PublisherRequest("NXB Trẻ")))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        (await SendAsync(HttpMethod.Post, AdminUrl, admin, new PublisherRequest("nxb trẻ")))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Create_InvalidRequest_Returns400()
    {
        var admin = await LoginAsAdminAsync();

        (await SendAsync(HttpMethod.Post, AdminUrl, admin, new PublisherRequest("")))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Update_AndDelete_WorkAsExpected()
    {
        var admin = await LoginAsAdminAsync();
        var first = (await (await SendAsync(HttpMethod.Post, AdminUrl, admin, new PublisherRequest("NXB Trẻ")))
            .Content.ReadFromJsonAsync<PublisherResponse>())!;
        await SendAsync(HttpMethod.Post, AdminUrl, admin, new PublisherRequest("NXB Kim Đồng"));

        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{first.Id}", admin, new PublisherRequest("nxb kim đồng")))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);

        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
        var updatedResp = await SendAsync(HttpMethod.Put, $"{AdminUrl}/{first.Id}", admin,
            new PublisherRequest("NXB Trẻ (mới)"));
        updatedResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = (await updatedResp.Content.ReadFromJsonAsync<PublisherResponse>())!;
        updated.Name.Should().Be("NXB Trẻ (mới)");
        updated.UpdatedAt.Should().BeAfter(updated.CreatedAt);

        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{first.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{first.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{Guid.NewGuid()}", admin, new PublisherRequest("Ai đó")))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PublicListAndGet_ArePaginatedAndFilterable()
    {
        var admin = await LoginAsAdminAsync();
        foreach (var name in new[] { "NXB Trẻ", "NXB Kim Đồng", "NXB Hội Nhà Văn", "NXB Giáo Dục", "NXB Văn Học" })
            (await SendAsync(HttpMethod.Post, AdminUrl, admin, new PublisherRequest(name))).EnsureSuccessStatusCode();

        var defaultPage = await (await SendAsync(HttpMethod.Get, PublicUrl))
            .Content.ReadFromJsonAsync<PagedResult<PublisherResponse>>();
        defaultPage!.Page.Should().Be(1);
        defaultPage.PageSize.Should().Be(20);
        defaultPage.TotalCount.Should().Be(5);
        defaultPage.Items.Select(p => p.Name).Should().BeInAscendingOrder();

        var page2 = await (await SendAsync(HttpMethod.Get, $"{PublicUrl}?page=2&pageSize=2"))
            .Content.ReadFromJsonAsync<PagedResult<PublisherResponse>>();
        page2!.Items.Should().HaveCount(2);

        var search = await (await SendAsync(HttpMethod.Get, $"{PublicUrl}?search=kim đồng"))
            .Content.ReadFromJsonAsync<PagedResult<PublisherResponse>>();
        search!.Items.Should().ContainSingle().Which.Name.Should().Be("NXB Kim Đồng");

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
