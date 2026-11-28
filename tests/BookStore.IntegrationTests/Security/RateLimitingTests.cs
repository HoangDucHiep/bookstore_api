using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BookStore.Application.Auth;
using BookStore.IntegrationTests.Auth;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Security;

[Collection(PostgresCollection.Name)]
public class RateLimitingTests(PostgresFixture postgres) : AuthApiTestBase(postgres)
{
    [Fact]
    public async Task AuthEndpoint_DefaultLimit_SixthRequestWithinOneMinuteReturns429ProblemDetailsWithTraceId()
    {
        await using var factory = new BookStoreApiFactory(Db.Database.GetConnectionString()!);
        using var client = factory.CreateClient();

        for (var i = 0; i < 5; i++)
        {
            var ok = await client.PostAsJsonAsync(
                "/api/v1/auth/resend-confirmation",
                new ResendConfirmationRequest("nobody@example.com"));
            ok.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/resend-confirmation")
        {
            Content = JsonContent.Create(new ResendConfirmationRequest("nobody@example.com")),
        };
        request.Headers.Add("X-Correlation-Id", "rate-limit-auth-trace");

        var blocked = await client.SendAsync(request);

        blocked.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        blocked.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        using var json = JsonDocument.Parse(await blocked.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("status").GetInt32().Should().Be(429);
        json.RootElement.GetProperty("traceId").GetString().Should().Be("rate-limit-auth-trace");
    }

    [Fact]
    public async Task GlobalLimiter_ExceedingLimit_Returns429ProblemDetailsWithTraceId()
    {
        await using var factory = new BookStoreApiFactory(Db.Database.GetConnectionString()!)
            .WithWebHostBuilder(b => b.UseSetting("RateLimiting:GlobalPermitLimit", "3"));
        using var client = factory.CreateClient();

        for (var i = 0; i < 3; i++)
        {
            var ok = await client.GetAsync("/api/v1/health");
            ok.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/health");
        request.Headers.Add("X-Correlation-Id", "rate-limit-global-trace");

        var blocked = await client.SendAsync(request);

        blocked.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        blocked.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        using var json = JsonDocument.Parse(await blocked.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("status").GetInt32().Should().Be(429);
        json.RootElement.GetProperty("traceId").GetString().Should().Be("rate-limit-global-trace");
    }

    [Fact]
    public async Task GlobalLimiter_AuthenticatedUsers_ArePartitionedByUserId()
    {
        var userA = await SignUpAndLoginAsync("usera@example.com");
        var userB = await SignUpAndLoginAsync("userb@example.com");

        await using var factory = new BookStoreApiFactory(Db.Database.GetConnectionString()!)
            .WithWebHostBuilder(b => b.UseSetting("RateLimiting:GlobalPermitLimit", "2"));
        using var client = factory.CreateClient();

        for (var i = 0; i < 2; i++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "/test/auth/any-user");
            req.Headers.Authorization = new("Bearer", userA.AccessToken);
            (await client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using var blockedA = new HttpRequestMessage(HttpMethod.Get, "/test/auth/any-user");
        blockedA.Headers.Authorization = new("Bearer", userA.AccessToken);
        (await client.SendAsync(blockedA)).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        using var allowedB = new HttpRequestMessage(HttpMethod.Get, "/test/auth/any-user");
        allowedB.Headers.Authorization = new("Bearer", userB.AccessToken);
        (await client.SendAsync(allowedB)).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
