using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace BookStore.IntegrationTests.Auth;

[Collection(PostgresCollection.Name)]
public class JwtConfigurationTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("")]
    [InlineData("too-short")]
    public void Startup_WithMissingOrShortSecret_Fails(string secret)
    {
        using var factory = new BookStoreApiFactory(postgres.ConnectionString)
            .WithWebHostBuilder(b => b.UseSetting("Jwt:Secret", secret));

        var act = () => factory.CreateClient();

        act.Should().Throw<OptionsValidationException>().WithMessage("*Jwt:Secret*");
    }
}
