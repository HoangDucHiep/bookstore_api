using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Catalog.Authors;
using BookStore.Application.Catalog.Books;
using BookStore.Application.Catalog.Books.Images;
using BookStore.Application.Catalog.Categories;
using BookStore.Application.Catalog.Publishers;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;

namespace BookStore.IntegrationTests.Catalog;

[Collection(PostgresCollection.Name)]
public class BookImageTests(PostgresFixture postgres) : CatalogApiTestBase(postgres), IDisposable
{
    private readonly string _uploads = Path.Combine(Path.GetTempPath(), "bookstore-tests-" + Guid.NewGuid().ToString("N"));

    protected override IReadOnlyDictionary<string, string> ExtraSettings => new Dictionary<string, string>(base.ExtraSettings)
    {
        ["Storage:Local:Path"] = _uploads,
    };

    public void Dispose()
    {
        if (Directory.Exists(_uploads))
            Directory.Delete(_uploads, recursive: true);
    }

    private static string ImagesUrl(Guid bookId) => $"/api/v1/admin/books/{bookId}/images";

    private string PathOf(string url) => Path.Combine(_uploads, url["/uploads/".Length..].Replace('/', Path.DirectorySeparatorChar));

    private string[] StoredFiles() =>
        Directory.Exists(_uploads) ? Directory.GetFiles(_uploads, "*", SearchOption.AllDirectories) : [];

    private async Task<T> CreateAsync<T>(string url, string token, object body)
    {
        var response = await SendAsync(HttpMethod.Post, url, token, body);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private async Task<Guid> CreateBookAsync(string admin)
    {
        var category = await CreateAsync<CategoryResponse>("/api/v1/admin/categories", admin, new CategoryRequest("Văn học"));
        var publisher = await CreateAsync<PublisherResponse>("/api/v1/admin/publishers", admin, new PublisherRequest("NXB Trẻ"));
        var author = await CreateAsync<AuthorResponse>("/api/v1/admin/authors", admin, new AuthorRequest("Nguyễn Nhật Ánh"));
        var book = await CreateAsync<BookDetailResponse>("/api/v1/admin/books", admin,
            new BookRequest("Dế Mèn Phiêu Lưu Ký", null, null, "Mô tả", 100_000, null, 10, 2020, 200,
                category.Id, publisher.Id, [author.Id], false));
        return book.Id;
    }

    private static byte[] PngBytes(int width = 40, int height = 30)
    {
        using var image = new Image<Rgb24>(width, height, new Rgb24(10, 120, 200));
        using var stream = new MemoryStream();
        image.SaveAsPng(stream, new PngEncoder());
        return stream.ToArray();
    }

    private Task<HttpResponseMessage> UploadAsync(Guid bookId, byte[] bytes, string? token, string fileName = "cover.png")
    {
        var form = new MultipartFormDataContent { { new ByteArrayContent(bytes), "file", fileName } };
        var request = new HttpRequestMessage(HttpMethod.Post, ImagesUrl(bookId)) { Content = form };
        if (token is not null)
            request.Headers.Authorization = new("Bearer", token);
        return Client.SendAsync(request);
    }

    private async Task<BookImageResponse> UploadOkAsync(string admin, Guid bookId, byte[]? bytes = null)
    {
        var response = await UploadAsync(bookId, bytes ?? PngBytes(), admin);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<BookImageResponse>())!;
    }

    private async Task<BookDetailResponse> GetBookAsync(string url, string? token = null) =>
        (await (await SendAsync(HttpMethod.Get, url, token)).Content.ReadFromJsonAsync<BookDetailResponse>())!;

    [Fact]
    public async Task Upload_ValidImage_StoresMainAndThumbnailWebpWithGuidNames()
    {
        var admin = await LoginAsAdminAsync();
        var bookId = await CreateBookAsync(admin);

        var response = await UploadAsync(bookId, PngBytes(2400, 1600), admin, "../../ten nguoi dung.png");

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var image = (await response.Content.ReadFromJsonAsync<BookImageResponse>())!;
        image.IsPrimary.Should().BeTrue();
        image.SortOrder.Should().Be(0);
        foreach (var url in new[] { image.Url, image.ThumbnailUrl })
        {
            Path.GetFileNameWithoutExtension(url).Replace("-thumb", "").Should().MatchRegex("^[0-9a-f]{8}-([0-9a-f]{4}-){3}[0-9a-f]{12}$");
            Path.GetExtension(url).Should().Be(".webp");
            File.Exists(PathOf(url)).Should().BeTrue();
        }
        var main = Image.Identify(await File.ReadAllBytesAsync(PathOf(image.Url)));
        var thumb = Image.Identify(await File.ReadAllBytesAsync(PathOf(image.ThumbnailUrl)));
        main.Metadata.DecodedImageFormat.Should().BeOfType<WebpFormat>();
        Math.Max(main.Width, main.Height).Should().Be(1200);
        Math.Max(thumb.Width, thumb.Height).Should().Be(300);

        var served = await Client.GetAsync(image.Url);
        served.StatusCode.Should().Be(HttpStatusCode.OK);
        served.Content.Headers.ContentType!.MediaType.Should().Be("image/webp");
        served.Headers.CacheControl!.Public.Should().BeTrue();
        served.Headers.CacheControl.MaxAge.Should().BePositive();

        var location = response.Headers.Location!.ToString();
        var listed = await (await SendAsync(HttpMethod.Get, location, admin)).Content.ReadFromJsonAsync<List<BookImageResponse>>();
        listed.Should().ContainSingle().Which.Should().Be(image);
    }

    [Fact]
    public async Task Upload_TextFileRenamedAsJpg_Returns400AndStoresNothing()
    {
        var admin = await LoginAsAdminAsync();
        var bookId = await CreateBookAsync(admin);

        var response = await UploadAsync(bookId, "khong phai anh"u8.ToArray(), admin, "fake.jpg");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Db.BookImages.CountAsync()).Should().Be(0);
        StoredFiles().Should().BeEmpty();
    }

    [Fact]
    public async Task Upload_FileOverFiveMegabytes_Returns400()
    {
        var admin = await LoginAsAdminAsync();
        var bookId = await CreateBookAsync(admin);
        var big = new byte[5 * 1024 * 1024 + 1];
        PngBytes().CopyTo(big, 0);

        var response = await UploadAsync(bookId, big, admin);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Db.BookImages.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Upload_BodyOverRequestLimit_IsRejectedBeforeAnythingIsStored()
    {
        var admin = await LoginAsAdminAsync();
        var bookId = await CreateBookAsync(admin);

        var response = await UploadAsync(bookId, new byte[8 * 1024 * 1024], admin);

        // Kestrel thật trả 413; TestServer không có giới hạn body nên chỉ giới hạn multipart (báo 400) chặn được.
        response.StatusCode.Should().BeOneOf(HttpStatusCode.RequestEntityTooLarge, HttpStatusCode.BadRequest);
        (await Db.BookImages.CountAsync()).Should().Be(0);
        StoredFiles().Should().BeEmpty();
    }

    [Fact]
    public async Task Upload_SeventhImage_Returns422()
    {
        var admin = await LoginAsAdminAsync();
        var bookId = await CreateBookAsync(admin);
        for (var i = 0; i < 6; i++)
            await UploadOkAsync(admin, bookId);

        var response = await UploadAsync(bookId, PngBytes(), admin);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Db.BookImages.CountAsync()).Should().Be(6);
        StoredFiles().Should().HaveCount(12);
    }

    [Fact]
    public async Task Upload_ConcurrentRequests_NeverExceedSixImages()
    {
        var admin = await LoginAsAdminAsync();
        var bookId = await CreateBookAsync(admin);
        var bytes = PngBytes();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => UploadAsync(bookId, bytes, admin)));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(6);
        responses.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity).Should().Be(4);
        (await Db.BookImages.CountAsync()).Should().Be(6);
        (await Db.BookImages.CountAsync(i => i.IsPrimary)).Should().Be(1);
        StoredFiles().Should().HaveCount(12);
    }

    [Fact]
    public async Task SetPrimary_SwitchesPrimaryAndKeepsExactlyOne()
    {
        var admin = await LoginAsAdminAsync();
        var bookId = await CreateBookAsync(admin);
        var first = await UploadOkAsync(admin, bookId);
        var second = await UploadOkAsync(admin, bookId);
        var third = await UploadOkAsync(admin, bookId);

        var response = await SendAsync(HttpMethod.Put, $"{ImagesUrl(bookId)}/{third.Id}/primary", admin);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var images = await Db.BookImages.AsNoTracking().Where(i => i.BookId == bookId).ToListAsync();
        images.Where(i => i.IsPrimary).Select(i => i.Id).Should().Equal(third.Id);
        images.Select(i => i.Id).Should().BeEquivalentTo([first.Id, second.Id, third.Id]);
    }

    [Fact]
    public async Task SetPrimary_UnknownImage_Returns404()
    {
        var admin = await LoginAsAdminAsync();
        var bookId = await CreateBookAsync(admin);

        var response = await SendAsync(HttpMethod.Put, $"{ImagesUrl(bookId)}/{Guid.NewGuid()}/primary", admin);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Reorder_ChangesSortOrderAndBookDetailListsImagesInThatOrder()
    {
        var admin = await LoginAsAdminAsync();
        var bookId = await CreateBookAsync(admin);
        var a = await UploadOkAsync(admin, bookId);
        var b = await UploadOkAsync(admin, bookId);
        var c = await UploadOkAsync(admin, bookId);

        var response = await SendAsync(HttpMethod.Put, $"{ImagesUrl(bookId)}/order", admin,
            new ReorderBookImagesRequest([c.Id, a.Id, b.Id]));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var book = await GetBookAsync($"/api/v1/admin/books/{bookId}", admin);
        book.Images.Select(i => i.Id).Should().Equal(c.Id, a.Id, b.Id);
        book.Images.Select(i => i.SortOrder).Should().Equal(0, 1, 2);
        book.Images.Single(i => i.IsPrimary).Id.Should().Be(a.Id);
    }

    [Fact]
    public async Task Reorder_IncompleteList_Returns422()
    {
        var admin = await LoginAsAdminAsync();
        var bookId = await CreateBookAsync(admin);
        var a = await UploadOkAsync(admin, bookId);
        await UploadOkAsync(admin, bookId);

        var response = await SendAsync(HttpMethod.Put, $"{ImagesUrl(bookId)}/order", admin,
            new ReorderBookImagesRequest([a.Id]));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Delete_RemovesRecordAndBothFiles()
    {
        var admin = await LoginAsAdminAsync();
        var bookId = await CreateBookAsync(admin);
        var image = await UploadOkAsync(admin, bookId);

        var response = await SendAsync(HttpMethod.Delete, $"{ImagesUrl(bookId)}/{image.Id}", admin);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Db.BookImages.CountAsync()).Should().Be(0);
        File.Exists(PathOf(image.Url)).Should().BeFalse();
        File.Exists(PathOf(image.ThumbnailUrl)).Should().BeFalse();
    }

    [Fact]
    public async Task Delete_WhenFileAlreadyMissing_StillSucceeds()
    {
        var admin = await LoginAsAdminAsync();
        var bookId = await CreateBookAsync(admin);
        var image = await UploadOkAsync(admin, bookId);
        File.Delete(PathOf(image.Url));

        var response = await SendAsync(HttpMethod.Delete, $"{ImagesUrl(bookId)}/{image.Id}", admin);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Db.BookImages.CountAsync()).Should().Be(0);
        File.Exists(PathOf(image.ThumbnailUrl)).Should().BeFalse();
    }

    [Fact]
    public async Task Delete_PrimaryImage_PromotesNextBySortOrder()
    {
        var admin = await LoginAsAdminAsync();
        var bookId = await CreateBookAsync(admin);
        var first = await UploadOkAsync(admin, bookId);
        var second = await UploadOkAsync(admin, bookId);
        await UploadOkAsync(admin, bookId);

        await SendAsync(HttpMethod.Delete, $"{ImagesUrl(bookId)}/{first.Id}", admin);

        var images = await Db.BookImages.AsNoTracking().Where(i => i.BookId == bookId).ToListAsync();
        images.Should().HaveCount(2);
        images.Single(i => i.IsPrimary).Id.Should().Be(second.Id);
    }

    [Fact]
    public async Task BookDetail_Public_IncludesImages_ButNotForSoftDeletedBook()
    {
        var admin = await LoginAsAdminAsync();
        var bookId = await CreateBookAsync(admin);
        var image = await UploadOkAsync(admin, bookId);
        var slug = (await GetBookAsync($"/api/v1/admin/books/{bookId}", admin)).Slug;

        var publicBook = await GetBookAsync($"/api/v1/books/slug/{slug}");
        publicBook.Images.Should().ContainSingle().Which.Should().Be(image);

        await SendAsync(HttpMethod.Delete, $"/api/v1/admin/books/{bookId}", admin);
        (await SendAsync(HttpMethod.Get, $"/api/v1/books/slug/{slug}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await UploadAsync(bookId, PngBytes(), admin)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Db.BookImages.CountAsync()).Should().Be(0);
        (await Db.BookImages.IgnoreQueryFilters().CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Endpoints_AsCustomer_Return403()
    {
        var admin = await LoginAsAdminAsync();
        var bookId = await CreateBookAsync(admin);
        var customer = await SignUpCustomerAsync();

        (await UploadAsync(bookId, PngBytes(), customer)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Put, $"{ImagesUrl(bookId)}/{Guid.NewGuid()}/primary", customer)).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Delete, $"{ImagesUrl(bookId)}/{Guid.NewGuid()}", customer)).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Endpoints_WithoutToken_Return401()
    {
        var bookId = Guid.NewGuid();

        (await UploadAsync(bookId, PngBytes(), token: null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Put, $"{ImagesUrl(bookId)}/order")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Delete, $"{ImagesUrl(bookId)}/{Guid.NewGuid()}")).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);
    }
}
