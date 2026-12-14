using System.Net;
using BookStore.IntegrationTests.Auth;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Security;

[Collection(PostgresCollection.Name)]
public class SecurityHeadersAndHttpsTests(PostgresFixture postgres) : AuthApiTestBase(postgres)
{
    [Fact]
    public async Task ApiResponse_InProduction_IncludesAllSecurityHeaders()
    {
        await using var factory = new BookStoreApiFactory(Db.Database.GetConnectionString()!, "Production");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        AssertStandardSecurityHeaders(response);
        response.Headers.GetValues("Content-Security-Policy")
            .Should().ContainSingle("default-src 'none'; frame-ancestors 'none'");
    }

    [Fact]
    public async Task ErrorResponse_IncludesSecurityHeaders()
    {
        await using var factory = new BookStoreApiFactory(Db.Database.GetConnectionString()!, "Production");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/test/throw/notfound");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        AssertStandardSecurityHeaders(response);
    }

    [Fact]
    public async Task Swagger_InDevelopment_WorksWithCompatibleCsp()
    {
        await using var factory = new BookStoreApiFactory(Db.Database.GetConnectionString()!, "Development");
        using var client = factory.CreateClient();

        var ui = await client.GetAsync("/swagger/index.html");
        var spec = await client.GetAsync("/swagger/v1/swagger.json");

        ui.StatusCode.Should().Be(HttpStatusCode.OK);
        spec.StatusCode.Should().Be(HttpStatusCode.OK);
        AssertStandardSecurityHeaders(ui);
        var csp = ui.Headers.GetValues("Content-Security-Policy").Single();
        csp.Should().Contain("script-src 'self' 'unsafe-inline'").And.Contain("style-src 'self' 'unsafe-inline'");
    }

    [Fact]
    public async Task Swagger_InProduction_IsServedWithCompatibleCsp()
    {
        await using var factory = new BookStoreApiFactory(Db.Database.GetConnectionString()!, "Production");
        using var client = factory.CreateClient();

        var ui = await client.GetAsync("/swagger/index.html");

        ui.StatusCode.Should().Be(HttpStatusCode.OK);
        var csp = ui.Headers.GetValues("Content-Security-Policy").Single();
        csp.Should().Contain("script-src 'self' 'unsafe-inline'").And.Contain("style-src 'self' 'unsafe-inline'");
    }

    [Fact]
    public async Task UploadedImage_StillServedAsWebpWithSecurityHeaders()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"bookstore-sec-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            await using var factory = new BookStoreApiFactory(Db.Database.GetConnectionString()!, "Development")
                .WithWebHostBuilder(b => b.UseSetting("Storage:Local:Path", tempRoot));
            using var client = factory.CreateClient();

            var samplePath = Path.Combine(tempRoot, "sample.webp");
            await File.WriteAllBytesAsync(samplePath, [0x52, 0x49, 0x46, 0x46, 0x00, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50]);

            var response = await client.GetAsync("/uploads/sample.webp");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Content.Headers.ContentType!.MediaType.Should().Be("image/webp");
            AssertStandardSecurityHeaders(response);
            response.Headers.Contains("Cross-Origin-Resource-Policy").Should().BeFalse();
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task Production_HttpRequest_RedirectsToHttps_AndHttpsIncludesHsts()
    {
        await using var factory = new BookStoreApiFactory(Db.Database.GetConnectionString()!, "Production")
            .WithWebHostBuilder(b => b.UseSetting("HTTPS_PORT", "443"));
        using var client = factory.CreateClient(new() { AllowAutoRedirect = false });

        var httpResponse = await client.GetAsync("http://api.example.com/api/v1/health");
        var httpsResponse = await client.GetAsync("https://api.example.com/api/v1/health");

        httpResponse.StatusCode.Should().Be(HttpStatusCode.RedirectKeepVerb);
        httpResponse.Headers.Location!.ToString().Should().Be("https://api.example.com/api/v1/health");

        httpsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        httpsResponse.Headers.Contains("Strict-Transport-Security").Should().BeTrue();
    }

    [Fact]
    public async Task Development_HttpRequest_DoesNotRedirectAndOmitsHsts()
    {
        await using var factory = new BookStoreApiFactory(Db.Database.GetConnectionString()!, "Development")
            .WithWebHostBuilder(b => b.UseSetting("HTTPS_PORT", "443"));
        using var client = factory.CreateClient(new() { AllowAutoRedirect = false });

        var httpResponse = await client.GetAsync("http://api.example.com/api/v1/health");

        httpResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        httpResponse.Headers.Contains("Strict-Transport-Security").Should().BeFalse();
    }

    private static void AssertStandardSecurityHeaders(HttpResponseMessage response)
    {
        response.Headers.GetValues("X-Content-Type-Options").Should().ContainSingle("nosniff");
        response.Headers.GetValues("X-Frame-Options").Should().ContainSingle("DENY");
        response.Headers.GetValues("Referrer-Policy").Should().ContainSingle("no-referrer");
        response.Headers.GetValues("Permissions-Policy").Single().Should().NotBeNullOrWhiteSpace();
    }
}
