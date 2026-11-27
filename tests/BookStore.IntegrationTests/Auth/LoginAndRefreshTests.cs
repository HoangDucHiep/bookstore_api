using System.Net;
using System.Text.RegularExpressions;
using BookStore.Application.Auth;
using BookStore.Infrastructure.Auth;
using BookStore.Infrastructure.Persistence;
using Microsoft.Extensions.Options;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Auth;

[Collection(PostgresCollection.Name)]
public class LoginAndRefreshTests(PostgresFixture postgres) : AuthApiTestBase(postgres)
{
    private const string Email = "an@example.com";

    [Fact]
    public async Task Register_Confirm_Login_Refresh_Works()
    {
        var login = await SignUpAndLoginAsync(Email);
        login.AccessTokenExpiresAt.Should().BeCloseTo(Clock.UtcNow.AddMinutes(15), TimeSpan.FromSeconds(1));
        login.RefreshTokenExpiresAt.Should().BeCloseTo(Clock.UtcNow.AddDays(7), TimeSpan.FromSeconds(1));

        var refreshed = await ReadAuthAsync(await RefreshAsync(login.RefreshToken));

        refreshed.RefreshToken.Should().NotBe(login.RefreshToken);
        (await GetAsAsync("/test/auth/any-user", refreshed.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Login_StoresOnlyHashOfRefreshToken()
    {
        var login = await SignUpAndLoginAsync(Email);

        var stored = await Db.RefreshTokens.AsNoTracking().SingleAsync();

        stored.TokenHash.Should().NotBe(login.RefreshToken).And.HaveLength(64);
    }

    [Fact]
    public async Task Refresh_OldTokenReused_RevokesAllTokensOfUser()
    {
        var first = await SignUpAndLoginAsync(Email);
        var second = await ReadAuthAsync(await RefreshAsync(first.RefreshToken));
        var otherDevice = await ReadAuthAsync(await LoginAsync(Email));

        var reuse = await RefreshAsync(first.RefreshToken);

        reuse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await RefreshAsync(second.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await RefreshAsync(otherDevice.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Db.RefreshTokens.AsNoTracking().AnyAsync(t => t.RevokedAt == null)).Should().BeFalse();
    }

    [Fact]
    public async Task Reuse_DoesNotAffectOtherUsers()
    {
        var an = await SignUpAndLoginAsync(Email);
        var binh = await SignUpAndLoginAsync("binh@example.com");
        await RefreshAsync(an.RefreshToken);

        await RefreshAsync(an.RefreshToken);

        (await RefreshAsync(binh.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Refresh_SameTokenConcurrently_AtMostOneSucceedsAndNoTokenSurvives()
    {
        var login = await SignUpAndLoginAsync(Email);

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => RefreshAsync(login.RefreshToken)));

        results.Count(r => r.StatusCode == HttpStatusCode.OK).Should().BeLessThanOrEqualTo(1);
        results.Count(r => r.StatusCode == HttpStatusCode.Unauthorized).Should().BeGreaterThanOrEqualTo(4);
        // Có request thua nên theo ADR 0002 mọi token của user đã bị thu hồi.
        (await Db.RefreshTokens.AsNoTracking().AnyAsync(t => t.RevokedAt == null)).Should().BeFalse();
    }

    [Fact]
    public async Task Refresh_Expired_IsRejected()
    {
        var login = await SignUpAndLoginAsync(Email);
        Clock.UtcNow = Clock.UtcNow.AddDays(7).AddSeconds(1);

        (await RefreshAsync(login.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_UnknownToken_IsRejected() =>
        (await RefreshAsync("not-a-token")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task Refresh_UserDeactivated_IsRejectedAndTokenRevoked()
    {
        var login = await SignUpAndLoginAsync(Email);
        await Db.Database.ExecuteSqlRawAsync("UPDATE \"Users\" SET \"IsActive\" = false");

        (await RefreshAsync(login.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Db.RefreshTokens.AsNoTracking().AnyAsync(t => t.RevokedAt == null)).Should().BeFalse();
    }

    [Fact]
    public async Task Login_WrongPasswordAndUnknownEmail_ReturnIdenticalResponse()
    {
        await SignUpAndLoginAsync(Email);

        var wrongPassword = await LoginAsync(Email, "Wrong1234");
        var unknownEmail = await LoginAsync("nobody@example.com");

        wrongPassword.StatusCode.Should().Be(HttpStatusCode.Unauthorized).And.Be(unknownEmail.StatusCode);
        var a = await wrongPassword.Content.ReadAsStringAsync();
        var b = await unknownEmail.Content.ReadAsStringAsync();
        a.Should().Contain(SessionService.InvalidCredentialsMessage);
        // traceId khác nhau theo từng request nên bỏ ra trước khi so sánh.
        WithoutTraceId(a).Should().Be(WithoutTraceId(b));
    }

    [Fact]
    public async Task Login_UnconfirmedUser_IsBlocked()
    {
        await RegisterAsync(Email);

        var response = await LoginAsync(Email);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Db.RefreshTokens.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Login_UnconfirmedUserWithWrongPassword_DoesNotRevealState()
    {
        await RegisterAsync(Email);

        (await LoginAsync(Email, "Wrong1234")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_DeactivatedUser_IsBlocked()
    {
        await SignUpAndLoginAsync(Email);
        await Db.Database.ExecuteSqlRawAsync("UPDATE \"Users\" SET \"IsActive\" = false");

        (await LoginAsync(Email)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Login_EmailIsCaseInsensitive()
    {
        await SignUpAndLoginAsync(Email);

        (await LoginAsync(" AN@Example.com ")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Login_EmptyPassword_ReturnsValidationError() =>
        (await LoginAsync(Email, "")).StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [Fact]
    public async Task Logout_RevokesTokenSoRefreshFails()
    {
        var login = await SignUpAndLoginAsync(Email);

        (await LogoutAsync(login.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await RefreshAsync(login.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_UnknownOrRepeatedToken_StillSucceeds()
    {
        var login = await SignUpAndLoginAsync(Email);
        await LogoutAsync(login.RefreshToken);

        (await LogoutAsync(login.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await LogoutAsync("unknown")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Logout_OneSession_KeepsOtherSessionsAlive()
    {
        var phone = await SignUpAndLoginAsync(Email);
        var laptop = await ReadAuthAsync(await LoginAsync(Email));

        await LogoutAsync(phone.RefreshToken);

        (await RefreshAsync(laptop.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AdminOnlyEndpoint_BlocksAnonymousAndCustomer()
    {
        var customer = await SignUpAndLoginAsync(Email);

        (await Client.GetAsync("/test/auth/admin-only")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await GetAsAsync("/test/auth/admin-only", customer.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Unauthorized_And_Forbidden_ReturnProblemDetailsWithTraceId()
    {
        var customer = await SignUpAndLoginAsync(Email);

        var anonymous = await Client.GetAsync("/test/auth/admin-only");
        var forbidden = await GetAsAsync("/test/auth/admin-only", customer.AccessToken);

        foreach (var (response, status) in new[] { (anonymous, 401), (forbidden, 403) })
        {
            response.StatusCode.Should().Be((HttpStatusCode)status);
            response.Content.Headers.ContentType!.MediaType.Should().Contain("json");
            using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            json.RootElement.GetProperty("status").GetInt32().Should().Be(status);
            json.RootElement.GetProperty("traceId").GetString().Should().NotBeNullOrEmpty();
        }
    }

    [Fact]
    public async Task Logout_LosesRaceToRefresh_RevokesTokenIssuedByRefresh()
    {
        var login = await SignUpAndLoginAsync(Email);

        // Mô phỏng logout đã đọc token (RevokedAt = null) rồi refresh thắng trước khi logout ghi:
        // context riêng giữ bản đọc cũ trong change tracker.
        await using var staleDb = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Db.Database.GetConnectionString()).Options);
        await staleDb.RefreshTokens.ToListAsync();
        var service = new SessionService(staleDb, new IdentityPasswordHasher(), null!, new RefreshTokenRevoker(staleDb), Clock,
            Options.Create(new JwtOptions()));
        var refreshed = await ReadAuthAsync(await RefreshAsync(login.RefreshToken));

        await service.LogoutAsync(new RefreshTokenRequest(login.RefreshToken), default);

        (await RefreshAsync(refreshed.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminOnlyEndpoint_RejectsTamperedToken()
    {
        var customer = await SignUpAndLoginAsync(Email);
        var tampered = customer.AccessToken[..^4] + "AAAA";

        (await GetAsAsync("/test/auth/admin-only", tampered)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AccessToken_IssuedLongAgo_IsRejected()
    {
        await SignUpAndLoginAsync(Email);

        // Token hết hạn được validate theo giờ thật nên phát hành token với đồng hồ lùi lại một giờ.
        Clock.UtcNow = DateTime.UtcNow.AddHours(-1);
        var stale = await ReadAuthAsync(await LoginAsync(Email));

        (await GetAsAsync("/test/auth/any-user", stale.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CurrentUser_ExposesIdFromToken()
    {
        var login = await SignUpAndLoginAsync(Email);
        var userId = await Db.Users.AsNoTracking().Select(u => u.Id).SingleAsync();

        var body = await (await GetAsAsync("/test/auth/any-user", login.AccessToken)).Content.ReadAsStringAsync();

        body.Should().Contain(userId.ToString());
    }

    private static string WithoutTraceId(string json) => Regex.Replace(json, "\"traceId\":\"[^\"]*\"", "");
}
