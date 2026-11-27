using System.Net;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;

namespace BookStore.IntegrationTests.Health;

[Collection(PostgresCollection.Name)]
public class HealthEndpointTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("/api/v1/health")]
    [InlineData("/health")]
    public async Task GetHealth_DatabaseUp_Returns200(string path)
    {
        await using var factory = new BookStoreApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetHealth_DatabaseUnreachable_Returns503()
    {
        const string deadDb = "Host=localhost;Port=1;Database=x;Username=x;Password=x;Timeout=2";
        await using var factory = new BookStoreApiFactory(deadDb);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/health");

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }
}
