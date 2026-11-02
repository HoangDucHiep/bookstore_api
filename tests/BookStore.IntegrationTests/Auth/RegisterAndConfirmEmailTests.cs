using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using BookStore.Application.Auth;
using BookStore.Application.Common.Interfaces;
using BookStore.Infrastructure.Persistence;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace BookStore.IntegrationTests.Auth;

[Collection(PostgresCollection.Name)]
public partial class RegisterAndConfirmEmailTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const string Password = "Abcdef12";
    private static readonly DateTime Start = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    private readonly FakeClock _clock = new(Start);
    private AppDbContext _db = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync() => await StartAsync(permitLimit: 1000);

    public async Task DisposeAsync() => await StopAsync();

    private async Task StartAsync(int permitLimit)
    {
        _db = await TestDatabase.CreateAsync(postgres.ConnectionString);
        var baseFactory = new BookStoreApiFactory(_db.Database.GetConnectionString()!);
        _factory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("RateLimiting:AuthPermitLimit", permitLimit.ToString());
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<IClock>(_clock);
                // Tắt worker gửi mail để nó không đổi ScheduledAt của email test đang đọc.
                services.RemoveAll<IHostedService>();
            });
        });
        _client = _factory.CreateClient();
    }

    private async Task StopAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await _db.Database.EnsureDeletedAsync();
        await _db.DisposeAsync();
    }

    private Task<HttpResponseMessage> RegisterAsync(string email = "an@example.com", string password = Password) =>
        _client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest(email, password, "Nguyễn An"));

    private Task<HttpResponseMessage> ConfirmAsync(string token) =>
        _client.PostAsJsonAsync("/api/v1/auth/confirm-email", new ConfirmEmailRequest(token));

    private Task<HttpResponseMessage> ResendAsync(string email) =>
        _client.PostAsJsonAsync("/api/v1/auth/resend-confirmation", new ResendConfirmationRequest(email));

    /// <summary>Lấy token thô từ link trong email mới nhất của outbox (DB chỉ lưu hash).</summary>
    private async Task<string> LatestTokenAsync(string email)
    {
        var body = await _db.EmailOutbox.AsNoTracking()
            .Where(e => e.ToEmail == email)
            .OrderByDescending(e => e.ScheduledAt)
            .Select(e => e.Body).FirstAsync();
        return TokenInLink().Match(body).Groups[1].Value;
    }

    [GeneratedRegex("token=([A-Za-z0-9_-]+)")]
    private static partial Regex TokenInLink();

    private async Task<bool> IsConfirmedAsync(string email) =>
        await _db.Users.AsNoTracking().Where(u => u.Email == email).Select(u => u.EmailConfirmed).SingleAsync();

    [Fact]
    public async Task Register_ThenConfirm_SetsEmailConfirmed()
    {
        var register = await RegisterAsync();
        register.StatusCode.Should().Be(HttpStatusCode.Created);
        (await IsConfirmedAsync("an@example.com")).Should().BeFalse();
        var token = await LatestTokenAsync("an@example.com");

        var confirm = await ConfirmAsync(token);

        confirm.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await IsConfirmedAsync("an@example.com")).Should().BeTrue();
    }

    [Fact]
    public async Task Register_StoresHashedPasswordAndHashedToken()
    {
        await RegisterAsync();
        var token = await LatestTokenAsync("an@example.com");

        var user = await _db.Users.AsNoTracking().SingleAsync();
        var stored = await _db.EmailTokens.AsNoTracking().SingleAsync();

        user.PasswordHash.Should().NotContain(Password);
        stored.TokenHash.Should().NotBe(token).And.HaveLength(64);
        stored.ExpiresAt.Should().Be(Start.AddHours(24));
    }

    [Fact]
    public async Task Register_QueuesConfirmationEmailInOutbox()
    {
        await RegisterAsync("An@Example.com ");

        var email = await _db.EmailOutbox.AsNoTracking().SingleAsync();
        email.ToEmail.Should().Be("an@example.com");
        email.Body.Should().Contain("token=").And.Contain("Nguyễn An");
    }

    [Fact]
    public async Task Register_DuplicateEmail_ReturnsConflictIgnoringCase()
    {
        await RegisterAsync("an@example.com");

        var second = await RegisterAsync("AN@example.com");

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await _db.Users.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Register_WeakPassword_ReturnsValidationProblemWithFieldKey()
    {
        var response = await RegisterAsync(password: "weak");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("errors").TryGetProperty("password", out _).Should().BeTrue();
        (await _db.Users.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Confirm_TokenUsedTwice_SecondIsRejected()
    {
        await RegisterAsync();
        var token = await LatestTokenAsync("an@example.com");
        await ConfirmAsync(token);

        var second = await ConfirmAsync(token);

        second.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Confirm_After24Hours_IsRejectedAndEmailStaysUnconfirmed()
    {
        await RegisterAsync();
        var token = await LatestTokenAsync("an@example.com");
        _clock.UtcNow = Start.AddHours(24).AddSeconds(1);

        var response = await ConfirmAsync(token);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await IsConfirmedAsync("an@example.com")).Should().BeFalse();
    }

    [Fact]
    public async Task Confirm_UnknownToken_IsRejected()
    {
        var response = await ConfirmAsync("not-a-real-token");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Confirm_SameTokenConcurrently_OnlyOneSucceeds()
    {
        await RegisterAsync();
        var token = await LatestTokenAsync("an@example.com");

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => ConfirmAsync(token)));

        results.Count(r => r.StatusCode == HttpStatusCode.NoContent).Should().Be(1);
        results.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity).Should().Be(4);
    }

    [Fact]
    public async Task Resend_ExistingAndUnknownEmail_ReturnSameResponse()
    {
        await RegisterAsync();

        var existing = await ResendAsync("an@example.com");
        var unknown = await ResendAsync("nobody@example.com");

        existing.StatusCode.Should().Be(HttpStatusCode.OK).And.Be(unknown.StatusCode);
        (await existing.Content.ReadAsStringAsync()).Should().Be(await unknown.Content.ReadAsStringAsync());
        (await _db.EmailOutbox.CountAsync(e => e.ToEmail == "nobody@example.com")).Should().Be(0);
    }

    [Fact]
    public async Task Resend_UnconfirmedUser_SendsNewTokenAndInvalidatesOld()
    {
        await RegisterAsync();
        var oldToken = await LatestTokenAsync("an@example.com");
        _clock.UtcNow = Start.AddMinutes(5);

        await ResendAsync("an@example.com");
        var newToken = await LatestTokenAsync("an@example.com");

        newToken.Should().NotBe(oldToken);
        (await ConfirmAsync(oldToken)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ConfirmAsync(newToken)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Resend_ConfirmedUser_SendsNoEmail()
    {
        await RegisterAsync();
        await ConfirmAsync(await LatestTokenAsync("an@example.com"));
        var before = await _db.EmailOutbox.CountAsync();

        var response = await ResendAsync("an@example.com");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await _db.EmailOutbox.CountAsync()).Should().Be(before);
    }

    [Fact]
    public async Task AuthEndpoints_ExceedingRateLimit_Return429()
    {
        await StopAsync();
        await StartAsync(permitLimit: 2);

        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
            codes.Add((await ResendAsync("nobody@example.com")).StatusCode);

        codes.Should().Equal(HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests);
    }
}
