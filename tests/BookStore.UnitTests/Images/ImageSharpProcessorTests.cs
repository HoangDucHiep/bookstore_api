using BookStore.Application.Common.Exceptions;
using BookStore.Infrastructure.Storage;
using FluentAssertions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;

namespace BookStore.UnitTests.Images;

public class ImageSharpProcessorTests
{
    private readonly ImageSharpProcessor _processor = new();

    [Fact]
    public async Task ProcessAsync_LargeImage_ResizesMainTo1200AndThumbnailTo300AsWebp()
    {
        var result = await _processor.ProcessAsync(TestImages.Png(2400, 1600), CancellationToken.None);

        var main = Image.Identify(result.Main);
        var thumb = Image.Identify(result.Thumbnail);
        main.Metadata.DecodedImageFormat.Should().BeOfType<WebpFormat>();
        thumb.Metadata.DecodedImageFormat.Should().BeOfType<WebpFormat>();
        (main.Width, main.Height).Should().Be((1200, 800));
        (thumb.Width, thumb.Height).Should().Be((300, 200));
    }

    [Fact]
    public async Task ProcessAsync_SmallImage_IsNotUpscaled()
    {
        var result = await _processor.ProcessAsync(TestImages.Jpeg(100, 80), CancellationToken.None);

        var main = Image.Identify(result.Main);
        var thumb = Image.Identify(result.Thumbnail);
        (main.Width, main.Height).Should().Be((100, 80));
        (thumb.Width, thumb.Height).Should().Be((100, 80));
    }

    [Fact]
    public async Task ProcessAsync_TruncatedImage_IsRejected()
    {
        var full = TestImages.Png(600, 600);

        var act = () => _processor.ProcessAsync(full[..(full.Length / 3)], CancellationToken.None);

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task ProcessAsync_ValidSignatureWithGarbageBody_IsRejected()
    {
        var corrupt = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5, 6, 7, 8 };

        var act = () => _processor.ProcessAsync(corrupt, CancellationToken.None);

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task ProcessAsync_ImageOverSixteenMegapixels_IsRejected()
    {
        var huge = TestImages.Png(5000, 3400);

        var act = () => _processor.ProcessAsync(huge, CancellationToken.None);

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task ProcessAsync_AnimatedImage_IsRejected()
    {
        var animated = TestImages.AnimatedWebp();

        var act = () => _processor.ProcessAsync(animated, CancellationToken.None);

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task ProcessAsync_ManyConcurrentCalls_AllCompleteThroughTheGate()
    {
        var png = TestImages.Png(800, 600);

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => _processor.ProcessAsync(png, CancellationToken.None)));

        results.Should().HaveCount(8);
    }

    [Fact]
    public async Task ProcessSingleAsync_LargeImage_ResizesLongSideToRequestedMaxAsWebp()
    {
        var result = await _processor.ProcessSingleAsync(TestImages.Png(2000, 1000), 512, CancellationToken.None);

        var image = Image.Identify(result);
        image.Metadata.DecodedImageFormat.Should().BeOfType<WebpFormat>();
        (image.Width, image.Height).Should().Be((512, 256));
    }

    [Fact]
    public async Task ProcessSingleAsync_SmallImage_IsNotUpscaled()
    {
        var result = await _processor.ProcessSingleAsync(TestImages.Jpeg(120, 90), 512, CancellationToken.None);

        var image = Image.Identify(result);
        image.Metadata.DecodedImageFormat.Should().BeOfType<WebpFormat>();
        (image.Width, image.Height).Should().Be((120, 90));
    }

    [Fact]
    public async Task ProcessSingleAsync_AnimatedImage_IsRejected()
    {
        var animated = TestImages.AnimatedWebp();

        var act = () => _processor.ProcessSingleAsync(animated, 512, CancellationToken.None);

        await act.Should().ThrowAsync<ValidationException>();
    }
}
