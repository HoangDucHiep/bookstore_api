using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using BookStore.Application.Auth;
using BookStore.Domain.Users;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Auth;

[Collection(PostgresCollection.Name)]
public partial class PasswordManagementTests(PostgresFixture postgres) : AuthApiTestBase(postgres)
{
    private const string Email = "an@example.com";
    private const string NewPassword = "NewPass123";

    private Task<HttpResponseMessage> ForgotPasswordAsync(string email) =>
        Client.PostAsJsonAsync("/api/v1/auth/forgot-password", new ForgotPasswordRequest(email));

    private Task<HttpResponseMessage> ResetPasswordAsync(string token, string newPassword = NewPassword) =>
        Client.PostAsJsonAsync("/api/v1/auth/reset-password", new ResetPasswordRequest(token, newPassword));

    private Task<HttpResponseMessage> ChangePasswordAsync(string currentPassword, string newPassword, string? accessToken = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/change-password")
        {
            Content = JsonContent.Create(new ChangePasswordRequest(currentPassword, newPassword)),
        };
        if (accessToken is not null)
            request.Headers.Authorization = new("Bearer", accessToken);
        return Client.SendAsync(request);
    }

    private async Task<string> LatestEmailTokenAsync(string email, string templateName = "reset-password")
    {
        var body = await Db.EmailOutbox.AsNoTracking()
            .Where(e => e.ToEmail == email && e.TemplateName == templateName)
            .OrderByDescending(e => e.ScheduledAt)
            .Select(e => e.Body)
            .FirstAsync();
        return TokenInLink().Match(body).Groups[1].Value;
    }

    [GeneratedRegex("token=([A-Za-z0-9_-]+)")]
    private static partial Regex TokenInLink();

    [Fact]
    public async Task ForgotPassword_ExistingAndUnknownEmail_ReturnSameResponse()
    {
        await SignUpAndLoginAsync(Email);
        var beforeOutbox = await Db.EmailOutbox.CountAsync();

        var existing = await ForgotPasswordAsync(" AN@Example.com ");
        var unknown = await ForgotPasswordAsync("nobody@example.com");

        existing.StatusCode.Should().Be(HttpStatusCode.OK).And.Be(unknown.StatusCode);
        (await existing.Content.ReadAsStringAsync()).Should().Be(await unknown.Content.ReadAsStringAsync());
        (await Db.EmailOutbox.CountAsync(e => e.ToEmail == "nobody@example.com")).Should().Be(0);
        (await Db.EmailOutbox.CountAsync()).Should().Be(beforeOutbox + 1);
    }

    [Fact]
    public async Task ForgotPassword_StoresHashedTokenWith30MinuteLifetime()
    {
        await SignUpAndLoginAsync(Email);

        await ForgotPasswordAsync(Email);
        var rawToken = await LatestEmailTokenAsync(Email);

        var stored = await Db.EmailTokens.AsNoTracking()
            .Where(t => t.Type == EmailTokenType.ResetPassword)
            .SingleAsync();
        stored.TokenHash.Should().NotBe(rawToken).And.HaveLength(64);
        stored.ExpiresAt.Should().BeCloseTo(Clock.UtcNow.AddMinutes(30), TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task ForgotPassword_DeactivatedUser_SendsNoEmailAndReturnsSameResponse()
    {
        await SignUpAndLoginAsync(Email);
        var beforeOutbox = await Db.EmailOutbox.CountAsync();
        await Db.Database.ExecuteSqlRawAsync("UPDATE \"Users\" SET \"IsActive\" = false");

        var deactivated = await ForgotPasswordAsync(Email);
        var unknown = await ForgotPasswordAsync("nobody@example.com");

        deactivated.StatusCode.Should().Be(HttpStatusCode.OK);
        (await deactivated.Content.ReadAsStringAsync()).Should().Be(await unknown.Content.ReadAsStringAsync());
        (await Db.EmailOutbox.CountAsync()).Should().Be(beforeOutbox);
    }

    [Fact]
    public async Task ForgotPassword_ThenResetPassword_AllowsLoginWithNewPassword()
    {
        await SignUpAndLoginAsync(Email);
        await ForgotPasswordAsync(Email);
        var token = await LatestEmailTokenAsync(Email);

        var reset = await ResetPasswordAsync(token);

        reset.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await LoginAsync(Email, Password)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await LoginAsync(Email, NewPassword)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ForgotPassword_CalledTwice_InvalidatesPreviousResetToken()
    {
        await SignUpAndLoginAsync(Email);
        await ForgotPasswordAsync(Email);
        var firstToken = await LatestEmailTokenAsync(Email);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(5);

        await ForgotPasswordAsync(Email);
        var secondToken = await LatestEmailTokenAsync(Email);

        secondToken.Should().NotBe(firstToken);
        (await ResetPasswordAsync(firstToken)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ResetPasswordAsync(secondToken)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ResetPassword_TokenUsedTwice_SecondIsRejected()
    {
        await SignUpAndLoginAsync(Email);
        await ForgotPasswordAsync(Email);
        var token = await LatestEmailTokenAsync(Email);
        (await ResetPasswordAsync(token)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var second = await ResetPasswordAsync(token, "AnotherPass1");

        second.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await LoginAsync(Email, NewPassword)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ResetPassword_After30Minutes_IsRejected()
    {
        await SignUpAndLoginAsync(Email);
        await ForgotPasswordAsync(Email);
        var token = await LatestEmailTokenAsync(Email);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(30).AddSeconds(1);

        var response = await ResetPasswordAsync(token);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await LoginAsync(Email, Password)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await LoginAsync(Email, NewPassword)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ResetPassword_UnknownOrConfirmEmailToken_IsRejected()
    {
        await RegisterAsync(Email);
        var confirmToken = await LatestEmailTokenAsync(Email, "confirm-email");

        (await ResetPasswordAsync("not-a-real-token")).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ResetPasswordAsync(confirmToken)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task ResetPassword_SameTokenConcurrently_OnlyOneSucceeds()
    {
        await SignUpAndLoginAsync(Email);
        await ForgotPasswordAsync(Email);
        var token = await LatestEmailTokenAsync(Email);

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => ResetPasswordAsync(token)));

        results.Count(r => r.StatusCode == HttpStatusCode.NoContent).Should().Be(1);
        results.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity).Should().Be(4);
    }

    [Fact]
    public async Task ResetPassword_WeakPassword_ReturnsValidationError()
    {
        var response = await ResetPasswordAsync("some-token", "weak");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("errors").TryGetProperty("newPassword", out _).Should().BeTrue();
    }

    [Fact]
    public async Task ResetPassword_RevokesExistingRefreshTokens()
    {
        var login = await SignUpAndLoginAsync(Email);
        await ForgotPasswordAsync(Email);
        var token = await LatestEmailTokenAsync(Email);

        (await ResetPasswordAsync(token)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await RefreshAsync(login.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ResetPassword_DeactivatedUser_IsRejected()
    {
        await SignUpAndLoginAsync(Email);
        await ForgotPasswordAsync(Email);
        var token = await LatestEmailTokenAsync(Email);
        await Db.Database.ExecuteSqlRawAsync("UPDATE \"Users\" SET \"IsActive\" = false");

        var locked = await ResetPasswordAsync(token);
        var invalid = await ResetPasswordAsync("not-a-real-token");

        locked.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using var lockedJson = JsonDocument.Parse(await locked.Content.ReadAsStringAsync());
        using var invalidJson = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync());
        lockedJson.RootElement.GetProperty("detail").GetString()
            .Should().Be(invalidJson.RootElement.GetProperty("detail").GetString());
        (await Db.EmailTokens.AsNoTracking().SingleAsync(t => t.Type == EmailTokenType.ResetPassword))
            .UsedAt.Should().BeNull();
    }

    [Fact]
    public async Task ChangePassword_ValidCurrentPassword_UpdatesPasswordAndAllowsLoginWithNew()
    {
        var login = await SignUpAndLoginAsync(Email);

        var response = await ChangePasswordAsync(Password, NewPassword, login.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await LoginAsync(Email, Password)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await LoginAsync(Email, NewPassword)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ChangePassword_WrongCurrentPassword_IsRejected()
    {
        var login = await SignUpAndLoginAsync(Email);

        var response = await ChangePasswordAsync("WrongOld12", NewPassword, login.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await LoginAsync(Email, Password)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ChangePassword_Anonymous_ReturnsUnauthorized()
    {
        var response = await ChangePasswordAsync(Password, NewPassword);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ChangePassword_WeakNewPassword_ReturnsValidationError()
    {
        var login = await SignUpAndLoginAsync(Email);

        var response = await ChangePasswordAsync(Password, "weak", login.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("errors").TryGetProperty("newPassword", out _).Should().BeTrue();
    }

    [Fact]
    public async Task ChangePassword_RevokesExistingRefreshTokens()
    {
        var login = await SignUpAndLoginAsync(Email);

        (await ChangePasswordAsync(Password, NewPassword, login.AccessToken)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await RefreshAsync(login.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
