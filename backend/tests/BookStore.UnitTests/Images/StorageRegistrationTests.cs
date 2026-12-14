using Amazon.S3;
using BookStore.Application.Common.Interfaces;
using BookStore.Infrastructure;
using BookStore.Infrastructure.Storage;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace BookStore.UnitTests.Images;

public sealed class StorageRegistrationTests : IDisposable
{
    private const string TestAccessKeyId = "AKIA-REG-TEST-KEY";
    private const string TestSecretAccessKey = "secret-reg-test-value-xyz";
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "bookstore-reg-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    private ServiceProvider BuildProvider(Dictionary<string, string?> settings)
    {
        settings.TryAdd("ConnectionStrings:Default", "Host=localhost;Database=bookstore;Username=postgres;Password=postgres");
        var config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        var env = Substitute.For<IHostEnvironment>();
        env.ContentRootPath.Returns(_tempRoot);
        services.AddSingleton(env);
        services.AddLogging();
        services.AddInfrastructure(config);
        return services.BuildServiceProvider();
    }

    private static Dictionary<string, string?> ValidR2Settings() => new()
    {
        ["Storage:Provider"] = "R2",
        ["R2:AccountId"] = "acc123",
        ["R2:AccessKeyId"] = TestAccessKeyId,
        ["R2:SecretAccessKey"] = TestSecretAccessKey,
        ["R2:BucketName"] = "bookstore-bucket",
        ["R2:PublicBaseUrl"] = "https://cdn.example.com",
    };

    [Theory]
    [InlineData(null)]
    [InlineData("Local")]
    [InlineData("local")]
    public void AddInfrastructure_DefaultOrLocalProvider_RegistersLocalFileStorage(string? provider)
    {
        var settings = new Dictionary<string, string?> { ["Storage:Local:Path"] = _tempRoot };
        if (provider is not null)
            settings["Storage:Provider"] = provider;

        using var sp = BuildProvider(settings);

        sp.GetRequiredService<IFileStorage>().Should().BeOfType<LocalFileStorage>();
        sp.GetService<LocalFileStorage>().Should().NotBeNull();
    }

    [Theory]
    [InlineData("R2")]
    [InlineData("r2")]
    public void AddInfrastructure_R2Provider_RegistersR2FileStorageAndConfiguredS3Client(string provider)
    {
        var settings = ValidR2Settings();
        settings["Storage:Provider"] = provider;

        using var sp = BuildProvider(settings);

        sp.GetRequiredService<IFileStorage>().Should().BeOfType<R2FileStorage>();
        sp.GetService<LocalFileStorage>().Should().BeNull();
        var s3Config = sp.GetRequiredService<IAmazonS3>().Config.Should().BeOfType<AmazonS3Config>().Which;
        s3Config.ServiceURL.Should().Be("https://acc123.r2.cloudflarestorage.com/");
        s3Config.AuthenticationRegion.Should().Be("auto");
        s3Config.ForcePathStyle.Should().BeTrue();
    }

    [Fact]
    public void AddInfrastructure_UnknownProvider_ThrowsInvalidOperationException()
    {
        var act = () => BuildProvider(new Dictionary<string, string?> { ["Storage:Provider"] = "S3" });

        act.Should().Throw<InvalidOperationException>().WithMessage("*Storage:Provider*S3*");
    }

    [Theory]
    [InlineData("R2:AccountId")]
    [InlineData("R2:AccessKeyId")]
    [InlineData("R2:SecretAccessKey")]
    [InlineData("R2:BucketName")]
    [InlineData("R2:PublicBaseUrl")]
    public void AddInfrastructure_R2ProviderMissingOption_FailsValidationWithoutLeakingSecrets(string missingKey)
    {
        var settings = ValidR2Settings();
        settings.Remove(missingKey);
        using var sp = BuildProvider(settings);

        var act = () => sp.GetRequiredService<IFileStorage>();

        var ex = act.Should().Throw<OptionsValidationException>().Which;
        ex.Message.Should().Contain(missingKey);
        ex.ToString().Should().NotContain(TestAccessKeyId);
        ex.ToString().Should().NotContain(TestSecretAccessKey);
    }
}
