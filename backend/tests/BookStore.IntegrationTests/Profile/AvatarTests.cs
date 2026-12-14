using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Profile;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;

namespace BookStore.IntegrationTests.Profile;

[Collection(PostgresCollection.Name)]
public class AvatarTests(PostgresFixture postgres) : ProfileAndAddressTestBase(postgres), IDisposable
{
    private const string AvatarEndpoint = "/api/v1/me/avatar";
    private readonly string _uploads = Path.Combine(Path.GetTempPath(), "bookstore-avatar-tests-" + Guid.NewGuid().ToString("N"));

    protected override IReadOnlyDictionary<string, string> ExtraSettings => new Dictionary<string, string>(base.ExtraSettings)
    {
        ["Storage:Local:Path"] = _uploads,
    };

    public void Dispose()
    {
        if (Directory.Exists(_uploads))
            Directory.Delete(_uploads, recursive: true);
    }

    private string PathOf(string url) =>
        Path.Combine(_uploads, url["/uploads/".Length..].Replace('/', Path.DirectorySeparatorChar));

    private string[] StoredFiles() =>
        Directory.Exists(_uploads) ? Directory.GetFiles(_uploads, "*", SearchOption.AllDirectories) : [];

    private static byte[] PngBytes(int width = 40, int height = 30)
    {
        using var image = new Image<Rgb24>(width, height, new Rgb24(10, 120, 200));
        using var stream = new MemoryStream();
        image.SaveAsPng(stream, new PngEncoder());
        return stream.ToArray();
    }

    private static byte[] JpegBytes(int width = 40, int height = 30)
    {
        using var image = new Image<Rgb24>(width, height, new Rgb24(200, 80, 40));
        using var stream = new MemoryStream();
        image.SaveAsJpeg(stream, new JpegEncoder());
        return stream.ToArray();
    }

    private static byte[] AnimatedWebpBytes()
    {
        using var image = new Image<Rgb24>(40, 30, new Rgb24(200, 30, 30));
        using var second = new Image<Rgb24>(40, 30, new Rgb24(30, 200, 30));
        image.Frames.AddFrame(second.Frames.RootFrame);
        using var stream = new MemoryStream();
        image.SaveAsWebp(stream, new WebpEncoder());
        return stream.ToArray();
    }

    private Task<HttpResponseMessage> UploadAvatarAsync(byte[] bytes, string? token, string fileName = "avatar.png")
    {
        var form = new MultipartFormDataContent { { new ByteArrayContent(bytes), "file", fileName } };
        var request = new HttpRequestMessage(HttpMethod.Post, AvatarEndpoint) { Content = form };
        if (token is not null)
            request.Headers.Authorization = new("Bearer", token);
        return Client.SendAsync(request);
    }

    private async Task<ProfileResponse> UploadAvatarOkAsync(string token, byte[]? bytes = null, string fileName = "avatar.png")
    {
        var response = await UploadAvatarAsync(bytes ?? PngBytes(), token, fileName);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<ProfileResponse>())!;
    }

    [Fact]
    public async Task UploadAndDeleteAvatar_WithoutToken_Return401()
    {
        (await UploadAvatarAsync(PngBytes(), token: null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Client.DeleteAsync(AvatarEndpoint)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task UploadAvatar_ValidLargeImage_Stores512WebpUnderAvatarsPrefixAndExposesInGetMe()
    {
        var login = await SignUpAndLoginAsync("an@example.com");

        var response = await UploadAvatarAsync(PngBytes(1600, 800), login.AccessToken, "../../user name.png");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var profile = (await response.Content.ReadFromJsonAsync<ProfileResponse>())!;
        profile.AvatarUrl.Should().NotBeNull();
        profile.AvatarUrl.Should().StartWith("/uploads/avatars/");
        Path.GetFileNameWithoutExtension(profile.AvatarUrl!).Should().MatchRegex("^[0-9a-f]{8}-([0-9a-f]{4}-){3}[0-9a-f]{12}$");
        Path.GetExtension(profile.AvatarUrl!).Should().Be(".webp");
        File.Exists(PathOf(profile.AvatarUrl!)).Should().BeTrue();

        var stored = Image.Identify(await File.ReadAllBytesAsync(PathOf(profile.AvatarUrl!)));
        stored.Metadata.DecodedImageFormat.Should().BeOfType<WebpFormat>();
        Math.Max(stored.Width, stored.Height).Should().Be(512);
        (stored.Width, stored.Height).Should().Be((512, 256));

        var getMe = await (await SendAsync(HttpMethod.Get, "/api/v1/me", login.AccessToken))
            .Content.ReadFromJsonAsync<ProfileResponse>();
        getMe!.AvatarUrl.Should().Be(profile.AvatarUrl);

        var served = await Client.GetAsync(profile.AvatarUrl);
        served.StatusCode.Should().Be(HttpStatusCode.OK);
        served.Content.Headers.ContentType!.MediaType.Should().Be("image/webp");
    }

    [Fact]
    public async Task UploadAvatar_TextFileRenamedAsJpg_Returns400AndKeepsExistingAvatar()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        var initial = await UploadAvatarOkAsync(login.AccessToken);

        var response = await UploadAvatarAsync("khong phai anh"u8.ToArray(), login.AccessToken, "fake.jpg");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var current = await Db.Users.AsNoTracking().SingleAsync();
        current.AvatarUrl.Should().Be(initial.AvatarUrl);
        File.Exists(PathOf(initial.AvatarUrl!)).Should().BeTrue();
        StoredFiles().Should().HaveCount(1);
    }

    [Fact]
    public async Task UploadAvatar_AnimatedOrCorruptOrOversized_Returns400AndKeepsExistingAvatar()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        var initial = await UploadAvatarOkAsync(login.AccessToken);

        var oversized = new byte[5 * 1024 * 1024 + 1];
        PngBytes().CopyTo(oversized, 0);
        (await UploadAvatarAsync(oversized, login.AccessToken)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await UploadAvatarAsync(AnimatedWebpBytes(), login.AccessToken, "anim.webp")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await UploadAvatarAsync([0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4], login.AccessToken, "bad.jpg")).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var current = await Db.Users.AsNoTracking().SingleAsync();
        current.AvatarUrl.Should().Be(initial.AvatarUrl);
        File.Exists(PathOf(initial.AvatarUrl!)).Should().BeTrue();
        StoredFiles().Should().HaveCount(1);
    }

    [Fact]
    public async Task UploadAvatar_BodyOverRequestLimit_IsRejectedAndKeepsExistingAvatar()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        var initial = await UploadAvatarOkAsync(login.AccessToken);

        var response = await UploadAvatarAsync(new byte[8 * 1024 * 1024], login.AccessToken);

        response.StatusCode.Should().BeOneOf(HttpStatusCode.RequestEntityTooLarge, HttpStatusCode.BadRequest);
        StoredFiles().Should().ContainSingle().Which.Should().Be(PathOf(initial.AvatarUrl!));
    }

    [Fact]
    public async Task UploadAvatar_ReplacingExisting_DeletesOldFileFromStorage()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        var first = await UploadAvatarOkAsync(login.AccessToken, PngBytes());

        var second = await UploadAvatarOkAsync(login.AccessToken, JpegBytes(), "second.jpg");

        second.AvatarUrl.Should().NotBeNull();
        second.AvatarUrl.Should().NotBe(first.AvatarUrl);
        File.Exists(PathOf(first.AvatarUrl!)).Should().BeFalse();
        File.Exists(PathOf(second.AvatarUrl!)).Should().BeTrue();
        StoredFiles().Should().HaveCount(1);
    }

    [Fact]
    public async Task UploadAvatar_OnlyChangesCaller()
    {
        var an = await SignUpAndLoginAsync("an@example.com");
        var binh = await SignUpAndLoginAsync("binh@example.com");
        var binhInitial = await UploadAvatarOkAsync(binh.AccessToken);

        await UploadAvatarOkAsync(an.AccessToken);

        var binhAfter = await Db.Users.AsNoTracking().SingleAsync(u => u.Email == "binh@example.com");
        binhAfter.AvatarUrl.Should().Be(binhInitial.AvatarUrl);
        File.Exists(PathOf(binhInitial.AvatarUrl!)).Should().BeTrue();
    }

    [Fact]
    public async Task UploadAvatar_ConcurrentRequestsBySameUser_LeaveOneStoredFileAndMatchingReference()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        var bytes = PngBytes(600, 600);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => UploadAvatarAsync(bytes, login.AccessToken)));

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK);
        var dbUrl = (await Db.Users.AsNoTracking().SingleAsync()).AvatarUrl;
        dbUrl.Should().NotBeNull();
        StoredFiles().Should().ContainSingle().Which.Should().Be(PathOf(dbUrl!));
    }

    [Fact]
    public async Task DeleteAvatar_RemovesFileAndClearsProfile_AndIsIdempotent()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        var uploaded = await UploadAvatarOkAsync(login.AccessToken);

        var deleteResponse = await SendAsync(HttpMethod.Delete, AvatarEndpoint, login.AccessToken);

        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
        File.Exists(PathOf(uploaded.AvatarUrl!)).Should().BeFalse();
        StoredFiles().Should().BeEmpty();
        var getMe = await (await SendAsync(HttpMethod.Get, "/api/v1/me", login.AccessToken))
            .Content.ReadFromJsonAsync<ProfileResponse>();
        getMe!.AvatarUrl.Should().BeNull();

        var secondDelete = await SendAsync(HttpMethod.Delete, AvatarEndpoint, login.AccessToken);
        secondDelete.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task DeleteAvatar_WhenFileAlreadyMissing_StillReturns204()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        var uploaded = await UploadAvatarOkAsync(login.AccessToken);
        File.Delete(PathOf(uploaded.AvatarUrl!));

        var response = await SendAsync(HttpMethod.Delete, AvatarEndpoint, login.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Db.Users.AsNoTracking().SingleAsync()).AvatarUrl.Should().BeNull();
    }

    [Fact]
    public async Task UploadAvatar_WithoutFileField_Returns400()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        using var form = new MultipartFormDataContent { { new StringContent("ignored"), "other" } };
        using var request = new HttpRequestMessage(HttpMethod.Post, AvatarEndpoint) { Content = form };
        request.Headers.Authorization = new("Bearer", login.AccessToken);

        var response = await Client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UploadAndDeleteAvatar_WhenUserDeleted_Return404()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        await Db.Users.ExecuteDeleteAsync();

        (await UploadAvatarAsync(PngBytes(), login.AccessToken)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Delete, AvatarEndpoint, login.AccessToken)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ReplaceAndDeleteAvatar_WhenOldUrlDeleteThrows_StillSucceeds()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        var user = await Db.Users.SingleAsync();
        // Giả lập URL từ provider khác khiến LocalFileStorage.DeleteAsync ném ArgumentException.
        user.UpdateAvatar("https://cdn.example.com/avatars/legacy.webp");
        await Db.SaveChangesAsync();

        var replaceResponse = await UploadAvatarAsync(PngBytes(), login.AccessToken);
        replaceResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = (await replaceResponse.Content.ReadFromJsonAsync<ProfileResponse>())!;
        updated.AvatarUrl.Should().StartWith("/uploads/avatars/");

        // Đặt lại URL ngoại lai rồi kiểm tra DELETE vẫn thành công.
        await Db.Users.Where(u => u.Id == user.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.AvatarUrl, "https://cdn.example.com/avatars/legacy.webp"));
        File.Delete(PathOf(updated.AvatarUrl!));

        var deleteResponse = await SendAsync(HttpMethod.Delete, AvatarEndpoint, login.AccessToken);
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Db.Users.AsNoTracking().SingleAsync()).AvatarUrl.Should().BeNull();
    }
}
