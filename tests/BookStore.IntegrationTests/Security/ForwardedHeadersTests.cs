using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Auth;
using BookStore.IntegrationTests.Auth;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStore.IntegrationTests.Security;

[Collection(PostgresCollection.Name)]
public class ForwardedHeadersTests(PostgresFixture postgres) : AuthApiTestBase(postgres)
{
    private WebApplicationFactory<Program> CreateFactoryWithProxyIp(
        IPAddress remoteIp,
        string environment = "Development",
        Action<IWebHostBuilder>? configure = null) =>
        new BookStoreApiFactory(Db.Database.GetConnectionString()!, environment).WithWebHostBuilder(builder =>
        {
            builder.UseSetting("RateLimiting:AuthPermitLimit", "1");
            builder.ConfigureServices(services =>
                services.AddTransient<IStartupFilter>(_ => new RemoteIpStartupFilter(remoteIp)));
            configure?.Invoke(builder);
        });

    [Fact]
    public async Task UntrustedProxy_IgnoresXForwardedForAndProto()
    {
        var untrustedProxy = IPAddress.Parse("203.0.113.99");
        await using var factory = CreateFactoryWithProxyIp(untrustedProxy);
        using var client = factory.CreateClient();

        using var first = CreateResendRequest("198.51.100.1", "https");
        using var second = CreateResendRequest("198.51.100.2", "https");

        (await client.SendAsync(first)).StatusCode.Should().Be(HttpStatusCode.OK);
        // Header giả mạo bị bỏ qua nên cả hai request vẫn dùng chung bucket IP của proxy (203.0.113.99).
        (await client.SendAsync(second)).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task KnownProxy_HonorsXForwardedForForRateLimiting()
    {
        var trustedProxy = IPAddress.Parse("10.0.0.5");
        await using var factory = CreateFactoryWithProxyIp(
            trustedProxy,
            configure: b => b.UseSetting("ForwardedHeaders:KnownProxies:0", "10.0.0.5"));
        using var client = factory.CreateClient();

        using var clientAFirst = CreateResendRequest("198.51.100.10", "https");
        using var clientBFirst = CreateResendRequest("198.51.100.11", "https");
        using var clientASecond = CreateResendRequest("198.51.100.10", "https");

        (await client.SendAsync(clientAFirst)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.SendAsync(clientBFirst)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.SendAsync(clientASecond)).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task KnownNetwork_HonorsXForwardedForAndProtoInProduction()
    {
        var trustedProxy = IPAddress.Parse("172.20.1.10");
        await using var factory = CreateFactoryWithProxyIp(
            trustedProxy,
            environment: "Production",
            configure: b =>
            {
                b.UseSetting("ForwardedHeaders:KnownNetworks:0", "172.16.0.0/12");
                b.UseSetting("HTTPS_PORT", "443");
            });
        using var client = factory.CreateClient(new() { AllowAutoRedirect = false });

        using var request = new HttpRequestMessage(HttpMethod.Get, "http://api.example.com/api/v1/health");
        request.Headers.Add("X-Forwarded-For", "198.51.100.25");
        request.Headers.Add("X-Forwarded-Proto", "https");

        var response = await client.SendAsync(request);

        // X-Forwarded-Proto: https được tin cậy nên không bị HTTPS redirection chuyển hướng, và HSTS được bật.
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.Contains("Strict-Transport-Security").Should().BeTrue();
    }

    private static HttpRequestMessage CreateResendRequest(string forwardedFor, string forwardedProto)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/resend-confirmation")
        {
            Content = JsonContent.Create(new ResendConfirmationRequest("nobody@example.com")),
        };
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        request.Headers.Add("X-Forwarded-Proto", forwardedProto);
        return request;
    }

    private sealed class RemoteIpStartupFilter(IPAddress remoteIp) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, nxt) =>
            {
                context.Connection.RemoteIpAddress = remoteIp;
                await nxt();
            });
            next(app);
        };
    }
}
