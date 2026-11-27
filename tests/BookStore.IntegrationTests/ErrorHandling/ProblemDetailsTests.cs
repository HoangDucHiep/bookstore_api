using System.Net;
using System.Text.Json;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;

namespace BookStore.IntegrationTests.ErrorHandling;

[Collection(PostgresCollection.Name)]
public class ProblemDetailsTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("notfound", HttpStatusCode.NotFound)]
    [InlineData("conflict", HttpStatusCode.Conflict)]
    [InlineData("forbidden", HttpStatusCode.Forbidden)]
    [InlineData("rule", HttpStatusCode.UnprocessableEntity)]
    [InlineData("domain", HttpStatusCode.UnprocessableEntity)]
    [InlineData("validation", HttpStatusCode.BadRequest)]
    [InlineData("unexpected", HttpStatusCode.InternalServerError)]
    public async Task BusinessException_MapsToStatusWithTraceId(string kind, HttpStatusCode expected)
    {
        await using var factory = new BookStoreApiFactory(postgres.ConnectionString, "Production");
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/test/throw/{kind}");
        var body = await ReadJsonAsync(response);

        response.StatusCode.Should().Be(expected);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        body.GetProperty("status").GetInt32().Should().Be((int)expected);
        body.GetProperty("traceId").GetString().Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task ValidationException_ReturnsErrorsByField()
    {
        await using var factory = new BookStoreApiFactory(postgres.ConnectionString, "Production");
        using var client = factory.CreateClient();

        var body = await ReadJsonAsync(await client.GetAsync("/test/throw/validation"));

        body.GetProperty("errors").GetProperty("email")[0].GetString().Should().Be("Email không hợp lệ.");
    }

    [Fact]
    public async Task UnexpectedException_InProduction_HidesInternalDetails()
    {
        await using var factory = new BookStoreApiFactory(postgres.ConnectionString, "Production");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/test/throw/unexpected");
        var raw = await response.Content.ReadAsStringAsync();

        raw.Should().NotContain("SECRET-INTERNAL-DETAIL").And.NotContain("InvalidOperationException").And.NotContain(" at ");
    }

    [Fact]
    public async Task Request_WithCorrelationId_EchoesItAsHeaderAndTraceId()
    {
        await using var factory = new BookStoreApiFactory(postgres.ConnectionString, "Production");
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/test/throw/notfound");
        request.Headers.Add("X-Correlation-Id", "abc-123");

        var response = await client.SendAsync(request);
        var body = await ReadJsonAsync(response);

        response.Headers.GetValues("X-Correlation-Id").Should().ContainSingle("abc-123");
        body.GetProperty("traceId").GetString().Should().Be("abc-123");
    }

    [Fact]
    public async Task Request_WithUnsafeCorrelationId_ReplacesIt()
    {
        await using var factory = new BookStoreApiFactory(postgres.ConnectionString, "Production");
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/test/throw/notfound");
        request.Headers.Add("X-Correlation-Id", "bad id with spaces");

        var response = await client.SendAsync(request);

        response.Headers.GetValues("X-Correlation-Id").Single().Should().MatchRegex("^[0-9a-f]{32}$");
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
}
