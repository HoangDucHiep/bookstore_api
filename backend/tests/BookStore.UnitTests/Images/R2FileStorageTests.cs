using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using BookStore.Infrastructure.Storage;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace BookStore.UnitTests.Images;

public class R2FileStorageTests
{
    private const string TestAccessKeyId = "AKIA-TEST-ACCESS-KEY";
    private const string TestSecretAccessKey = "super-secret-r2-value-999";

    private static R2Options CreateOptions(string publicBaseUrl = "https://cdn.example.com") => new()
    {
        AccountId = "acc123",
        AccessKeyId = TestAccessKeyId,
        SecretAccessKey = TestSecretAccessKey,
        BucketName = "bookstore-bucket",
        PublicBaseUrl = publicBaseUrl,
    };

    private static (R2FileStorage Storage, IAmazonS3 S3, RecordingLogger<R2FileStorage> Logger) CreateSut(
        string publicBaseUrl = "https://cdn.example.com")
    {
        var s3 = Substitute.For<IAmazonS3>();
        var logger = new RecordingLogger<R2FileStorage>();
        var storage = new R2FileStorage(s3, Options.Create(CreateOptions(publicBaseUrl)), logger);
        return (storage, s3, logger);
    }

    [Fact]
    public void CreateClientConfig_ConfiguresR2EndpointRegionAndPathStyle()
    {
        var config = R2FileStorage.CreateClientConfig(CreateOptions());

        config.ServiceURL.Should().Be("https://acc123.r2.cloudflarestorage.com/");
        config.AuthenticationRegion.Should().Be("auto");
        config.ForcePathStyle.Should().BeTrue();
        config.RequestChecksumCalculation.Should().Be(RequestChecksumCalculation.WHEN_REQUIRED);
        config.ResponseChecksumValidation.Should().Be(ResponseChecksumValidation.WHEN_REQUIRED);
    }

    [Theory]
    [InlineData("https://cdn.example.com", "books/a.webp", "https://cdn.example.com/books/a.webp")]
    [InlineData("https://cdn.example.com/", "books/a.webp", "https://cdn.example.com/books/a.webp")]
    [InlineData("https://cdn.example.com/media/", "/books/a.webp", "https://cdn.example.com/media/books/a.webp")]
    [InlineData("https://cdn.example.com/media", "books/a.webp", "https://cdn.example.com/media/books/a.webp")]
    public async Task SaveAsync_ValidPath_UploadsToR2AndReturnsAbsolutePublicUrl(
        string publicBaseUrl, string path, string expectedUrl)
    {
        var (storage, s3, _) = CreateSut(publicBaseUrl);
        PutObjectRequest? captured = null;
        s3.PutObjectAsync(Arg.Do<PutObjectRequest>(r => captured = r), Arg.Any<CancellationToken>())
            .Returns(new PutObjectResponse { HttpStatusCode = HttpStatusCode.OK });
        await using var stream = new MemoryStream([1, 2, 3]);

        var url = await storage.SaveAsync(path, stream, "image/webp", CancellationToken.None);

        url.Should().Be(expectedUrl);
        captured.Should().NotBeNull();
        captured!.BucketName.Should().Be("bookstore-bucket");
        captured.Key.Should().Be("books/a.webp");
        captured.ContentType.Should().Be("image/webp");
        captured.InputStream.Should().BeSameAs(stream);
        captured.AutoCloseStream.Should().BeFalse();
        captured.DisablePayloadSigning.Should().BeTrue();
        captured.DisableDefaultChecksumValidation.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("../escape.webp")]
    [InlineData("books/../escape.webp")]
    [InlineData("books/./a.webp")]
    [InlineData("books//a.webp")]
    public async Task SaveAsync_InvalidOrTraversalPath_ThrowsArgumentExceptionWithoutCallingS3(string badPath)
    {
        var (storage, s3, _) = CreateSut();

        var act = () => storage.SaveAsync(badPath, new MemoryStream([1]), "image/webp", CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        await s3.DidNotReceiveWithAnyArgs().PutObjectAsync(default!, default);
    }

    [Fact]
    public async Task SaveAsync_WhenS3Throws_PropagatesWithoutLeakingCredentials()
    {
        var (storage, s3, logger) = CreateSut();
        s3.PutObjectAsync(Arg.Any<PutObjectRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new AmazonS3Exception("Upstream S3 failure") { StatusCode = HttpStatusCode.InternalServerError });

        var act = () => storage.SaveAsync("books/a.webp", new MemoryStream([1]), "image/webp", CancellationToken.None);

        var ex = (await act.Should().ThrowAsync<AmazonS3Exception>()).Which;
        ex.ToString().Should().NotContain(TestAccessKeyId);
        ex.ToString().Should().NotContain(TestSecretAccessKey);
        logger.Entries.Should().NotContain(e => e.Message.Contains(TestAccessKeyId) || e.Message.Contains(TestSecretAccessKey));
    }

    [Theory]
    [InlineData("https://cdn.example.com", "https://cdn.example.com/books/a.webp", "books/a.webp")]
    [InlineData("https://cdn.example.com/", "https://cdn.example.com/books/a.webp", "books/a.webp")]
    [InlineData("https://cdn.example.com/media/", "https://cdn.example.com/media/books/a.webp", "books/a.webp")]
    [InlineData("https://cdn.example.com/media", "https://cdn.example.com/media/books/a.webp", "books/a.webp")]
    public async Task DeleteAsync_ValidPublicUrl_DeletesDerivedKey(string publicBaseUrl, string url, string expectedKey)
    {
        var (storage, s3, _) = CreateSut(publicBaseUrl);
        DeleteObjectRequest? captured = null;
        s3.DeleteObjectAsync(Arg.Do<DeleteObjectRequest>(r => captured = r), Arg.Any<CancellationToken>())
            .Returns(new DeleteObjectResponse { HttpStatusCode = HttpStatusCode.NoContent });

        await storage.DeleteAsync(url, CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.BucketName.Should().Be("bookstore-bucket");
        captured.Key.Should().Be(expectedKey);
    }

    [Fact]
    public async Task DeleteAsync_WhenObjectAlreadyMissing_DoesNotThrowOrWarn()
    {
        var (storage, s3, logger) = CreateSut();
        s3.DeleteObjectAsync(Arg.Any<DeleteObjectRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new AmazonS3Exception("Not Found") { StatusCode = HttpStatusCode.NotFound });

        await storage.DeleteAsync("https://cdn.example.com/books/missing.webp", CancellationToken.None);

        logger.Entries.Should().NotContain(e => e.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task DeleteAsync_WhenS3Fails_LogsWarningWithoutSecretsAndDoesNotThrow()
    {
        var (storage, s3, logger) = CreateSut();
        s3.DeleteObjectAsync(Arg.Any<DeleteObjectRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new AmazonS3Exception("Service unavailable") { StatusCode = HttpStatusCode.ServiceUnavailable });

        await storage.DeleteAsync("https://cdn.example.com/books/a.webp", CancellationToken.None);

        logger.Entries.Should().Contain(e => e.Level == LogLevel.Warning);
        logger.Entries.Should().NotContain(e =>
            e.Message.Contains(TestAccessKeyId, StringComparison.Ordinal) ||
            e.Message.Contains(TestSecretAccessKey, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("")]
    [InlineData("/uploads/books/a.webp")]
    [InlineData("https://other.example.com/books/a.webp")]
    [InlineData("https://cdn.example.com/media/../other/a.webp")]
    [InlineData("https://cdn.example.com/media/")]
    [InlineData("https://cdn.example.com/media/books/a.webp?version=1")]
    public async Task DeleteAsync_InvalidOrForeignUrl_LogsWarningAndSkipsS3(string badUrl)
    {
        var (storage, s3, logger) = CreateSut("https://cdn.example.com/media");

        await storage.DeleteAsync(badUrl, CancellationToken.None);

        await s3.DidNotReceiveWithAnyArgs().DeleteObjectAsync(default!, default);
        logger.Entries.Should().Contain(e => e.Level == LogLevel.Warning);
        logger.Entries.Should().NotContain(e =>
            e.Message.Contains(TestAccessKeyId, StringComparison.Ordinal) ||
            e.Message.Contains(TestSecretAccessKey, StringComparison.Ordinal));
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var message = formatter(state, exception);
            if (exception is not null)
                message = $"{message} {exception}";
            Entries.Add((logLevel, message));
        }
    }
}
