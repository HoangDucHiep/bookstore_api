using System.Text;
using BookStore.Application.Catalog.Books.Images;
using BookStore.Application.Common.Exceptions;
using FluentAssertions;

namespace BookStore.UnitTests.Images;

public class ImageUploadRulesTests
{
    public static TheoryData<string> SupportedImages => new() { "jpeg", "png", "webp" };

    private static byte[] Image(string kind) => kind switch
    {
        "jpeg" => TestImages.Jpeg(),
        "png" => TestImages.Png(),
        _ => TestImages.Webp(),
    };

    [Theory]
    [MemberData(nameof(SupportedImages))]
    public async Task ReadValidatedAsync_SupportedImage_ReturnsBytes(string kind)
    {
        var bytes = Image(kind);

        var result = await ImageUploadRules.ReadValidatedAsync(new MemoryStream(bytes), CancellationToken.None);

        result.Should().Equal(bytes);
    }

    [Fact]
    public async Task ReadValidatedAsync_TextFileRenamedAsJpg_IsRejected()
    {
        var text = new MemoryStream(Encoding.UTF8.GetBytes("day khong phai la anh, chi la van ban doi duoi .jpg"));

        var act = () => ImageUploadRules.ReadValidatedAsync(text, CancellationToken.None);

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task ReadValidatedAsync_EmptyFile_IsRejected()
    {
        var act = () => ImageUploadRules.ReadValidatedAsync(new MemoryStream(), CancellationToken.None);

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task ReadValidatedAsync_RiffThatIsNotWebp_IsRejected()
    {
        var wav = "RIFF\0\0\0\0WAVEfmt "u8.ToArray();

        var act = () => ImageUploadRules.ReadValidatedAsync(new MemoryStream(wav), CancellationToken.None);

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task ReadValidatedAsync_FileOverFiveMegabytes_IsRejectedEvenWithValidSignature()
    {
        var big = new byte[ImageUploadRules.MaxBytes + 1];
        TestImages.Jpeg().CopyTo(big, 0);

        var act = () => ImageUploadRules.ReadValidatedAsync(new MemoryStream(big), CancellationToken.None);

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task ReadValidatedAsync_FileExactlyFiveMegabytes_IsAccepted()
    {
        var exact = new byte[ImageUploadRules.MaxBytes];
        TestImages.Jpeg().CopyTo(exact, 0);

        var result = await ImageUploadRules.ReadValidatedAsync(new MemoryStream(exact), CancellationToken.None);

        result.Length.Should().Be(ImageUploadRules.MaxBytes);
    }
}
