using System.Net;
using System.Net.Http.Json;
using Amazon.S3;
using Amazon.S3.Model;
using BookStore.Application.Profile;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;

namespace BookStore.IntegrationTests.Profile;

[Collection(PostgresCollection.Name)]
public class AvatarR2Tests(PostgresFixture postgres) : ProfileAndAddressTestBase(postgres)
{
    private const string AvatarEndpoint = "/api/v1/me/avatar";
    private const string PublicBaseUrl = "https://cdn.example.com/media";

    private readonly IAmazonS3 _s3 = Substitute.For<IAmazonS3>();

    protected override IReadOnlyDictionary<string, string> ExtraSettings => new Dictionary<string, string>(base.ExtraSettings)
    {
        ["Storage:Provider"] = "R2",
        ["R2:AccountId"] = "acc123",
        ["R2:AccessKeyId"] = "test-access-key",
        ["R2:SecretAccessKey"] = "test-secret-key",
        ["R2:BucketName"] = "bookstore-bucket",
        ["R2:PublicBaseUrl"] = PublicBaseUrl,
    };

    protected override void ConfigureExtraServices(IServiceCollection services)
    {
        _s3.PutObjectAsync(Arg.Any<PutObjectRequest>(), Arg.Any<CancellationToken>())
            .Returns(new PutObjectResponse { HttpStatusCode = HttpStatusCode.OK });
        _s3.DeleteObjectAsync(Arg.Any<DeleteObjectRequest>(), Arg.Any<CancellationToken>())
            .Returns(new DeleteObjectResponse { HttpStatusCode = HttpStatusCode.NoContent });

        services.RemoveAll<IAmazonS3>();
        services.AddSingleton(_s3);
    }

    private static byte[] PngBytes()
    {
        using var image = new Image<Rgb24>(40, 30, new Rgb24(10, 120, 200));
        using var stream = new MemoryStream();
        image.SaveAsPng(stream, new PngEncoder());
        return stream.ToArray();
    }

    private Task<HttpResponseMessage> UploadAvatarAsync(string token)
    {
        var form = new MultipartFormDataContent { { new ByteArrayContent(PngBytes()), "file", "avatar.png" } };
        var request = new HttpRequestMessage(HttpMethod.Post, AvatarEndpoint) { Content = form };
        request.Headers.Authorization = new("Bearer", token);
        return Client.SendAsync(request);
    }

    [Fact]
    public async Task UploadReplaceAndDelete_WithR2Storage_PreservesAbsoluteUrlsAndDeletesOldKeys()
    {
        var login = await SignUpAndLoginAsync("an@example.com");

        var firstResponse = await UploadAvatarAsync(login.AccessToken);
        firstResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var first = (await firstResponse.Content.ReadFromJsonAsync<ProfileResponse>())!;
        first.AvatarUrl.Should().StartWith($"{PublicBaseUrl}/avatars/");
        first.AvatarUrl.Should().EndWith(".webp");

        var firstKey = first.AvatarUrl![(PublicBaseUrl.Length + 1)..];
        await _s3.Received(1).PutObjectAsync(
            Arg.Is<PutObjectRequest>(r => r.Key == firstKey && r.ContentType == "image/webp"),
            Arg.Any<CancellationToken>());

        var secondResponse = await UploadAvatarAsync(login.AccessToken);
        secondResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var second = (await secondResponse.Content.ReadFromJsonAsync<ProfileResponse>())!;
        second.AvatarUrl.Should().StartWith($"{PublicBaseUrl}/avatars/");
        second.AvatarUrl.Should().NotBe(first.AvatarUrl);

        await _s3.Received(1).DeleteObjectAsync(
            Arg.Is<DeleteObjectRequest>(r => r.Key == firstKey),
            Arg.Any<CancellationToken>());

        var secondKey = second.AvatarUrl![(PublicBaseUrl.Length + 1)..];
        var deleteResponse = await SendAsync(HttpMethod.Delete, AvatarEndpoint, login.AccessToken);
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        await _s3.Received(1).DeleteObjectAsync(
            Arg.Is<DeleteObjectRequest>(r => r.Key == secondKey),
            Arg.Any<CancellationToken>());
        (await Db.Users.AsNoTracking().SingleAsync()).AvatarUrl.Should().BeNull();
    }

    [Fact]
    public async Task ReplaceAndDelete_WhenStorageDeleteThrows_DoNotFailRequest()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        var first = (await (await UploadAvatarAsync(login.AccessToken)).Content.ReadFromJsonAsync<ProfileResponse>())!;

        _s3.DeleteObjectAsync(Arg.Any<DeleteObjectRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new AmazonS3Exception("Upstream delete error") { StatusCode = HttpStatusCode.InternalServerError });

        var replaceResponse = await UploadAvatarAsync(login.AccessToken);
        replaceResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var second = (await replaceResponse.Content.ReadFromJsonAsync<ProfileResponse>())!;
        second.AvatarUrl.Should().NotBe(first.AvatarUrl);
        (await Db.Users.AsNoTracking().SingleAsync()).AvatarUrl.Should().Be(second.AvatarUrl);

        var deleteResponse = await SendAsync(HttpMethod.Delete, AvatarEndpoint, login.AccessToken);
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Db.Users.AsNoTracking().SingleAsync()).AvatarUrl.Should().BeNull();
    }
}
