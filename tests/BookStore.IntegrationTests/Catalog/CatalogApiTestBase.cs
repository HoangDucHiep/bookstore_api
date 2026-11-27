using System.Net.Http.Json;
using BookStore.IntegrationTests.Auth;
using BookStore.IntegrationTests.Infrastructure;

namespace BookStore.IntegrationTests.Catalog;

public abstract class CatalogApiTestBase(PostgresFixture postgres) : AuthApiTestBase(postgres)
{
    protected const string AdminEmail = "admin@example.com";
    protected const string AdminPassword = "AdminPass123";

    protected override IReadOnlyDictionary<string, string> ExtraSettings => new Dictionary<string, string>
    {
        ["Admin:Email"] = AdminEmail,
        ["Admin:Password"] = AdminPassword,
    };

    protected async Task<string> LoginAsAdminAsync() =>
        (await ReadAuthAsync(await LoginAsync(AdminEmail, AdminPassword))).AccessToken;

    protected async Task<string> SignUpCustomerAsync(string email = "customer@example.com") =>
        (await SignUpAndLoginAsync(email)).AccessToken;

    protected Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string? accessToken = null, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (accessToken is not null)
            request.Headers.Authorization = new("Bearer", accessToken);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return Client.SendAsync(request);
    }
}
