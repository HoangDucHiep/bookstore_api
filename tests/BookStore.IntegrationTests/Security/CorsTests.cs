using System.Net;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;

namespace BookStore.IntegrationTests.Security;

[Collection(PostgresCollection.Name)]
public class CorsTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Development_Default_AllowsLocalhost3000AndRejectsOtherOrigins()
    {
        await using var factory = new BookStoreApiFactory(postgres.ConnectionString, "Development");
        using var client = factory.CreateClient();

        var allowed = await SendPreflightAsync(client, "http://localhost:3000");
        var disallowed = await SendPreflightAsync(client, "https://evil.example.com");

        allowed.Headers.GetValues("Access-Control-Allow-Origin").Should().ContainSingle("http://localhost:3000");
        allowed.Headers.GetValues("Access-Control-Allow-Credentials").Should().ContainSingle("true");
        disallowed.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
    }

    [Fact]
    public async Task AllowedOrigin_ActualRequest_ExposesHeadersNeededByBrowserClients()
    {
        await using var factory = new BookStoreApiFactory(postgres.ConnectionString, "Development");
        using var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/books");
        request.Headers.Add("Origin", "http://localhost:3000");

        var response = await client.SendAsync(request);

        var exposed = string.Join(",", response.Headers.GetValues("Access-Control-Expose-Headers"));
        exposed.Should().Contain("X-Correlation-Id").And.Contain("Retry-After").And.Contain("Location");
    }

    [Fact]
    public async Task Development_ConfiguredOrigins_AllowsConfiguredAndRejectsDefault()
    {
        await using var factory = new BookStoreApiFactory(postgres.ConnectionString, "Development")
            .WithWebHostBuilder(b => b.UseSetting("Cors:AllowedOrigins:0", "http://localhost:5173"));
        using var client = factory.CreateClient();

        var allowed = await SendPreflightAsync(client, "http://localhost:5173");
        var disallowed = await SendPreflightAsync(client, "http://localhost:3000");

        allowed.Headers.GetValues("Access-Control-Allow-Origin").Should().ContainSingle("http://localhost:5173");
        disallowed.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
    }

    [Fact]
    public async Task Production_WithoutConfiguredOrigins_AllowsNone()
    {
        await using var factory = new BookStoreApiFactory(postgres.ConnectionString, "Production");
        using var client = factory.CreateClient();

        var localhost = await SendPreflightAsync(client, "http://localhost:3000");
        var external = await SendPreflightAsync(client, "https://app.bookstore.vn");

        localhost.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
        external.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
    }

    [Fact]
    public async Task Production_ConfiguredOrigins_AllowsOnlyConfiguredOrigins()
    {
        await using var factory = new BookStoreApiFactory(postgres.ConnectionString, "Production")
            .WithWebHostBuilder(b => b.UseSetting("Cors:AllowedOrigins:0", "https://app.bookstore.vn"));
        using var client = factory.CreateClient();

        var allowed = await SendPreflightAsync(client, "https://app.bookstore.vn");
        var disallowed = await SendPreflightAsync(client, "https://evil.example.com");

        allowed.StatusCode.Should().Be(HttpStatusCode.NoContent);
        allowed.Headers.GetValues("Access-Control-Allow-Origin").Should().ContainSingle("https://app.bookstore.vn");
        allowed.Headers.GetValues("Access-Control-Allow-Credentials").Should().ContainSingle("true");
        disallowed.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
    }

    [Fact]
    public async Task Production_CommaSeparatedOrigins_AllowsEachConfiguredOrigin()
    {
        await using var factory = new BookStoreApiFactory(postgres.ConnectionString, "Production")
            .WithWebHostBuilder(b => b.UseSetting("Cors:AllowedOrigins", "https://a.bookstore.vn, https://b.bookstore.vn"));
        using var client = factory.CreateClient();

        var a = await SendPreflightAsync(client, "https://a.bookstore.vn");
        var b = await SendPreflightAsync(client, "https://b.bookstore.vn");
        var other = await SendPreflightAsync(client, "https://c.bookstore.vn");

        a.Headers.GetValues("Access-Control-Allow-Origin").Should().ContainSingle("https://a.bookstore.vn");
        b.Headers.GetValues("Access-Control-Allow-Origin").Should().ContainSingle("https://b.bookstore.vn");
        other.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
    }

    [Theory]
    [InlineData("*")]
    [InlineData("https://*.bookstore.vn")]
    public void Production_WithWildcardOrigin_FailsAtStartup(string wildcard)
    {
        using var factory = new BookStoreApiFactory(postgres.ConnectionString, "Production")
            .WithWebHostBuilder(b => b.UseSetting("Cors:AllowedOrigins:0", wildcard));

        var act = () => factory.CreateClient();

        act.Should().Throw<InvalidOperationException>().WithMessage("*CORS*");
    }

    private static Task<HttpResponseMessage> SendPreflightAsync(HttpClient client, string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/books");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        return client.SendAsync(request);
    }
}
