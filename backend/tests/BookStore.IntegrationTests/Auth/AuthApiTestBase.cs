using System.Net.Http.Json;
using System.Text.RegularExpressions;
using BookStore.Application.Auth;
using BookStore.Application.Common.Interfaces;
using BookStore.Infrastructure.BackgroundServices;
using BookStore.Infrastructure.Email;
using BookStore.Infrastructure.Persistence;
using BookStore.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BookStore.IntegrationTests.Auth;

/// <summary>Dựng API + database riêng cho mỗi test và các helper đăng ký/đăng nhập.</summary>
public abstract partial class AuthApiTestBase(PostgresFixture postgres) : IAsyncLifetime
{
    protected const string Password = "Abcdef12";

    // Access token được validate theo giờ thật nên đồng hồ giả phải bắt đầu từ bây giờ.
    protected readonly FakeClock Clock = new(DateTime.UtcNow);
    protected AppDbContext Db = null!;
    protected HttpClient Client = null!;
    private WebApplicationFactory<Program> _factory = null!;

    protected IServiceProvider Services => _factory.Services;

    protected virtual IReadOnlyDictionary<string, string> ExtraSettings => new Dictionary<string, string>();

    protected virtual void ConfigureExtraServices(IServiceCollection services) { }

    public async Task InitializeAsync()
    {
        Db = await TestDatabase.CreateAsync(postgres.ConnectionString);
        var settings = ExtraSettings;
        _factory = new BookStoreApiFactory(Db.Database.GetConnectionString()!).WithWebHostBuilder(builder =>
        {
            builder.UseSetting("RateLimiting:AuthPermitLimit", "1000");
            foreach (var (key, value) in settings)
                builder.UseSetting(key, value);
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<IClock>(Clock);
                // Chỉ tắt worker gửi mail (nó đổi ScheduledAt của email test đang đọc); giữ lại seeder Admin.
                foreach (var d in services.Where(d => d.ServiceType == typeof(IHostedService)
                                                      && d.ImplementationType == typeof(EmailOutboxWorker)).ToList())
                    services.Remove(d);
                // Job hết hạn đơn chỉ chạy khi test gọi tay, để đồng hồ giả và dữ liệu test không bị nó đổi giữa chừng.
                foreach (var d in services.Where(d => d.ServiceType == typeof(IHostedService)
                                                      && d.ImplementationType == typeof(ExpireOrdersWorker)).ToList())
                    services.Remove(d);
                ConfigureExtraServices(services);
            });
        });
        Client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await _factory.DisposeAsync();
        await Db.Database.EnsureDeletedAsync();
        await Db.DisposeAsync();
    }

    protected Task<HttpResponseMessage> RegisterAsync(string email) =>
        Client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest(email, Password, "Nguyễn An"));

    protected Task<HttpResponseMessage> LoginAsync(string email, string password = Password) =>
        Client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));

    protected Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
        Client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(refreshToken));

    protected Task<HttpResponseMessage> LogoutAsync(string refreshToken) =>
        Client.PostAsJsonAsync("/api/v1/auth/logout", new RefreshTokenRequest(refreshToken));

    protected async Task ConfirmEmailOfAsync(string email)
    {
        var body = await Db.EmailOutbox.AsNoTracking()
            .Where(e => e.ToEmail == email).OrderByDescending(e => e.ScheduledAt)
            .Select(e => e.Body).FirstAsync();
        var token = TokenInLink().Match(body).Groups[1].Value;
        (await Client.PostAsJsonAsync("/api/v1/auth/confirm-email", new ConfirmEmailRequest(token))).EnsureSuccessStatusCode();
    }

    /// <summary>Đăng ký, xác nhận email rồi đăng nhập; trả cặp token.</summary>
    protected async Task<AuthResponse> SignUpAndLoginAsync(string email)
    {
        (await RegisterAsync(email)).EnsureSuccessStatusCode();
        await ConfirmEmailOfAsync(email);
        return await ReadAuthAsync(await LoginAsync(email));
    }

    protected static async Task<AuthResponse> ReadAuthAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    protected Task<HttpResponseMessage> GetAsAsync(string url, string accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new("Bearer", accessToken);
        return Client.SendAsync(request);
    }

    [GeneratedRegex("token=([A-Za-z0-9_-]+)")]
    private static partial Regex TokenInLink();
}
