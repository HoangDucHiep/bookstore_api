using System.Text.Json;
using System.Threading.RateLimiting;
using BookStore.Api.Extensions;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace BookStore.UnitTests.Security;

public class RateLimitRejectedHandlerTests
{
    [Fact]
    public async Task HandleAsync_WithoutProblemDetailsService_WritesMinimalProblemJsonAndRetryAfter()
    {
        var httpContext = new DefaultHttpContext { TraceIdentifier = "trace-1", RequestServices = new ServiceCollection().BuildServiceProvider() };
        httpContext.Response.Body = new MemoryStream();
        var context = new OnRejectedContext { HttpContext = httpContext, Lease = new FakeLease(TimeSpan.FromSeconds(12)) };

        await RateLimitRejectedHandler.HandleAsync(context, CancellationToken.None);

        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
        httpContext.Response.Headers.RetryAfter.ToString().Should().Be("12");
        httpContext.Response.ContentType.Should().StartWith("application/problem+json");
        httpContext.Response.Body.Position = 0;
        using var json = await JsonDocument.ParseAsync(httpContext.Response.Body);
        json.RootElement.GetProperty("status").GetInt32().Should().Be(429);
        json.RootElement.GetProperty("traceId").GetString().Should().Be("trace-1");
    }

    private sealed class FakeLease(TimeSpan retryAfter) : RateLimitLease
    {
        public override bool IsAcquired => false;

        public override IEnumerable<string> MetadataNames => [MetadataName.RetryAfter.Name];

        public override bool TryGetMetadata(string metadataName, out object? metadata)
        {
            metadata = retryAfter;
            return metadataName == MetadataName.RetryAfter.Name;
        }
    }
}
