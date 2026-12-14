using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Common.Models;
using BookStore.Application.Users;
using BookStore.Domain.Users;
using BookStore.IntegrationTests.Catalog;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Users;

[Collection(PostgresCollection.Name)]
public class AdminUserTests(PostgresFixture postgres) : CatalogApiTestBase(postgres)
{
    private const string UsersUrl = "/api/v1/admin/users";

    private Task<HttpResponseMessage> SetActiveAsync(string? token, Guid userId, bool? isActive) =>
        SendAsync(HttpMethod.Put, $"{UsersUrl}/{userId}/active", token, new { isActive });

    private Task<Guid> UserIdOfAsync(string email) =>
        Db.Users.AsNoTracking().Where(u => u.Email == email).Select(u => u.Id).SingleAsync();

    private static async Task<PagedResult<AdminUserResponse>> ReadPageAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PagedResult<AdminUserResponse>>())!;
    }

    [Fact]
    public async Task Lock_RevokesRefreshTokensAndBlocksLogin_UnlockRestoresLogin()
    {
        var admin = await LoginAsAdminAsync();
        var session = await SignUpAndLoginAsync("an@example.com");
        var userId = await UserIdOfAsync("an@example.com");

        var locked = await SetActiveAsync(admin, userId, false);

        locked.StatusCode.Should().Be(HttpStatusCode.OK, await locked.Content.ReadAsStringAsync());
        (await locked.Content.ReadFromJsonAsync<AdminUserResponse>())!.IsActive.Should().BeFalse();
        (await Db.RefreshTokens.AsNoTracking().Where(t => t.UserId == userId).AllAsync(t => t.RevokedAt != null))
            .Should().BeTrue();
        (await RefreshAsync(session.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await LoginAsync("an@example.com")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await SetActiveAsync(admin, userId, true)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await LoginAsync("an@example.com")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Lock_IsIdempotent()
    {
        var admin = await LoginAsAdminAsync();
        await SignUpAndLoginAsync("an@example.com");
        var userId = await UserIdOfAsync("an@example.com");

        (await SetActiveAsync(admin, userId, false)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await SetActiveAsync(admin, userId, false)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await Db.Users.AsNoTracking().SingleAsync(u => u.Id == userId)).IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Lock_AdminAccount_Returns422AndStaysActive()
    {
        var admin = await LoginAsAdminAsync();
        var adminId = await UserIdOfAsync(AdminEmail);

        (await SetActiveAsync(admin, adminId, false)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        (await Db.Users.AsNoTracking().SingleAsync(u => u.Id == adminId)).IsActive.Should().BeTrue();
        (await LoginAsync(AdminEmail, AdminPassword)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SetActive_UnknownUser_Returns404_AndMissingBody_Returns400()
    {
        var admin = await LoginAsAdminAsync();
        await SignUpAndLoginAsync("an@example.com");
        var userId = await UserIdOfAsync("an@example.com");

        (await SetActiveAsync(admin, Guid.NewGuid(), false)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SetActiveAsync(admin, userId, null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Endpoints_CustomerToken_Returns403_AndAnonymousReturns401()
    {
        var customer = await SignUpCustomerAsync("an@example.com");
        var userId = await UserIdOfAsync("an@example.com");

        (await SendAsync(HttpMethod.Get, UsersUrl, customer)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SetActiveAsync(customer, userId, false)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Get, UsersUrl)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        (await Db.Users.AsNoTracking().SingleAsync(u => u.Id == userId)).IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task List_FiltersByRoleActiveAndSearch_AndNeverExposesPasswordHash()
    {
        var admin = await LoginAsAdminAsync();
        await SignUpAndLoginAsync("an@example.com");
        await SignUpAndLoginAsync("binh@example.com");
        await SetActiveAsync(admin, await UserIdOfAsync("binh@example.com"), false);

        var customers = await ReadPageAsync(await SendAsync(HttpMethod.Get, $"{UsersUrl}?role=Customer", admin));
        customers.Items.Select(u => u.Email).Should().BeEquivalentTo("an@example.com", "binh@example.com");
        customers.Items.Should().OnlyContain(u => u.Role == UserRole.Customer);

        var locked = await ReadPageAsync(await SendAsync(HttpMethod.Get, $"{UsersUrl}?isActive=false", admin));
        locked.Items.Select(u => u.Email).Should().Equal("binh@example.com");

        var search = await ReadPageAsync(await SendAsync(HttpMethod.Get, $"{UsersUrl}?search=BINH", admin));
        search.Items.Select(u => u.Email).Should().Equal("binh@example.com");

        var raw = await (await SendAsync(HttpMethod.Get, UsersUrl, admin)).Content.ReadAsStringAsync();
        raw.Should().NotContainEquivalentOf("passwordHash");
        raw.Should().Contain("\"role\":\"Admin\"");
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?pageSize=101")]
    [InlineData("?role=Owner")]
    public async Task List_InvalidQuery_Returns400(string query)
    {
        var admin = await LoginAsAdminAsync();

        (await SendAsync(HttpMethod.Get, UsersUrl + query, admin)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
