using Amazon.S3;
using BookStore.Application.Common.Interfaces;
using BookStore.Infrastructure.Storage;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BookStore.IntegrationTests.Catalog;

[Collection(PostgresCollection.Name)]
public class StorageConfigurationTests(PostgresFixture postgres)
{
    private const string TestAccessKeyId = "AKIA-INTEG-ACCESS-KEY";
    private const string TestSecretAccessKey = "super-secret-integ-value-123";

    [Fact]
    public void Startup_WithUnknownStorageProvider_Fails()
    {
        using var factory = new BookStoreApiFactory(postgres.ConnectionString)
            .WithWebHostBuilder(b => b.UseSetting("Storage:Provider", "Unknown"));

        var act = () => factory.CreateClient();

        act.Should().Throw<InvalidOperationException>().WithMessage("*Storage:Provider*");
    }

    [Theory]
    [InlineData("R2:AccountId")]
    [InlineData("R2:AccessKeyId")]
    [InlineData("R2:SecretAccessKey")]
    [InlineData("R2:BucketName")]
    [InlineData("R2:PublicBaseUrl")]
    public void Startup_WithR2ProviderAndMissingOption_FailsWithoutLeakingSecrets(string missingKey)
    {
        var settings = ValidR2Settings();
        settings[missingKey] = "";

        using var factory = new BookStoreApiFactory(postgres.ConnectionString)
            .WithWebHostBuilder(b =>
            {
                foreach (var (key, value) in settings)
                    b.UseSetting(key, value);
            });

        var act = () => factory.CreateClient();

        var ex = act.Should().Throw<OptionsValidationException>().Which;
        ex.Message.Should().Contain(missingKey);
        ex.ToString().Should().NotContain(TestAccessKeyId);
        ex.ToString().Should().NotContain(TestSecretAccessKey);
    }

    [Fact]
    public void Startup_WithR2ProviderAndValidConfig_ResolvesR2Storage()
    {
        using var factory = new BookStoreApiFactory(postgres.ConnectionString)
            .WithWebHostBuilder(b =>
            {
                foreach (var (key, value) in ValidR2Settings())
                    b.UseSetting(key, value);
            });

        using var client = factory.CreateClient();

        factory.Services.GetRequiredService<IFileStorage>().Should().BeOfType<R2FileStorage>();
        factory.Services.GetService<LocalFileStorage>().Should().BeNull();
        factory.Services.GetRequiredService<IAmazonS3>().Config.ServiceURL
            .Should().Be("https://acc123.r2.cloudflarestorage.com/");
    }

    private static Dictionary<string, string> ValidR2Settings() => new()
    {
        ["Storage:Provider"] = "R2",
        ["R2:AccountId"] = "acc123",
        ["R2:AccessKeyId"] = TestAccessKeyId,
        ["R2:SecretAccessKey"] = TestSecretAccessKey,
        ["R2:BucketName"] = "bookstore-bucket",
        ["R2:PublicBaseUrl"] = "https://cdn.example.com",
    };
}
