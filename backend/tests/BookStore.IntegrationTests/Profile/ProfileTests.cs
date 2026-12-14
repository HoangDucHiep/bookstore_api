using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Profile;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Profile;

[Collection(PostgresCollection.Name)]
public class ProfileTests(PostgresFixture postgres) : ProfileAndAddressTestBase(postgres)
{
    [Fact]
    public async Task GetMe_WithoutToken_Returns401()
    {
        var response = await Client.GetAsync("/api/v1/me");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetMe_ReturnsOwnProfile()
    {
        var login = await SignUpAndLoginAsync("an@example.com");

        var response = await SendAsync(HttpMethod.Get, "/api/v1/me", login.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var profile = (await response.Content.ReadFromJsonAsync<ProfileResponse>())!;
        profile.Email.Should().Be("an@example.com");
        profile.FullName.Should().Be("Nguyễn An");
        profile.Role.Should().Be("Customer");
        profile.Phone.Should().BeNull();
        profile.AvatarUrl.Should().BeNull();
    }

    [Fact]
    public async Task PutMe_UpdatesNameAndPhone_AndPersists()
    {
        var login = await SignUpAndLoginAsync("an@example.com");

        var response = await SendAsync(HttpMethod.Put, "/api/v1/me", login.AccessToken,
            new UpdateProfileRequest("Trần Bình", "0912345678"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var user = await Db.Users.AsNoTracking().SingleAsync();
        user.FullName.Should().Be("Trần Bình");
        user.Phone.Should().Be("0912345678");
        user.Email.Should().Be("an@example.com");
    }

    [Fact]
    public async Task PutMe_IgnoresEmailAndRoleInPayload()
    {
        var login = await SignUpAndLoginAsync("an@example.com");

        var response = await SendAsync(HttpMethod.Put, "/api/v1/me", login.AccessToken,
            new { fullName = "Bình", phone = (string?)null, email = "hacker@example.com", role = "Admin" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var user = await Db.Users.AsNoTracking().SingleAsync();
        user.Email.Should().Be("an@example.com");
        user.Role.ToString().Should().Be("Customer");
    }

    [Fact]
    public async Task PutMe_InvalidPhone_Returns400()
    {
        var login = await SignUpAndLoginAsync("an@example.com");

        var response = await SendAsync(HttpMethod.Put, "/api/v1/me", login.AccessToken,
            new UpdateProfileRequest("Bình", "abc"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PutMe_OnlyChangesCaller()
    {
        var an = await SignUpAndLoginAsync("an@example.com");
        await SignUpAndLoginAsync("binh@example.com");

        await SendAsync(HttpMethod.Put, "/api/v1/me", an.AccessToken, new UpdateProfileRequest("Đã Đổi", null));

        (await Db.Users.AsNoTracking().SingleAsync(u => u.Email == "binh@example.com")).FullName.Should().Be("Nguyễn An");
    }
}
