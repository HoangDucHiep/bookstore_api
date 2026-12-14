using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace BookStore.IntegrationTests.Security;

[Collection(PostgresCollection.Name)]
public class RateLimitingConfigurationTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("Production", "RateLimiting:AuthPermitLimit", "0")]
    [InlineData("Staging", "RateLimiting:AuthPermitLimit", "-1")]
    [InlineData("Production", "RateLimiting:GlobalPermitLimit", "0")]
    [InlineData("Production", "RateLimiting:CouponValidatePermitLimit", "0")]
    [InlineData("Production", "RateLimiting:Enabled", "false")]
    [InlineData("Development", "RateLimiting:AuthPermitLimit", "-5")]
    [InlineData("Development", "RateLimiting:CouponValidatePermitLimit", "0")]
    public void InvalidOrDisablingSetting_FailsAtStartupWithClearMessage(string environment, string key, string value)
    {
        using var factory = new BookStoreApiFactory(postgres.ConnectionString, environment)
            .WithWebHostBuilder(b => b.UseSetting(key, value));

        var act = () => factory.CreateClient();

        act.Should().Throw<OptionsValidationException>().WithMessage("*RateLimiting*");
    }

    [Theory]
    [InlineData("Development", "RateLimiting:GlobalPermitLimit", "0")]
    [InlineData("Testing", "RateLimiting:Enabled", "false")]
    public void DisablingInDevelopmentOrTesting_IsAllowed(string environment, string key, string value)
    {
        using var factory = new BookStoreApiFactory(postgres.ConnectionString, environment)
            .WithWebHostBuilder(b => b.UseSetting(key, value));

        var act = () => factory.CreateClient();

        act.Should().NotThrow();
    }
}
