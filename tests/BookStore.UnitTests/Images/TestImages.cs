using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;

namespace BookStore.UnitTests.Images;

internal static class TestImages
{
    public static byte[] Jpeg(int width = 40, int height = 30) => Encode(width, height, (img, s) => img.SaveAsJpeg(s, new JpegEncoder()));
    public static byte[] Png(int width = 40, int height = 30) => Encode(width, height, (img, s) => img.SaveAsPng(s, new PngEncoder()));
    public static byte[] Webp(int width = 40, int height = 30) => Encode(width, height, (img, s) => img.SaveAsWebp(s, new WebpEncoder()));

    public static byte[] AnimatedWebp()
    {
        using var image = new Image<Rgb24>(40, 30, new Rgb24(200, 30, 30));
        using var second = new Image<Rgb24>(40, 30, new Rgb24(30, 200, 30));
        image.Frames.AddFrame(second.Frames.RootFrame);
        using var stream = new MemoryStream();
        image.SaveAsWebp(stream, new WebpEncoder());
        return stream.ToArray();
    }

    private static byte[] Encode(int width, int height, Action<Image<Rgb24>, Stream> save)
    {
        using var image = new Image<Rgb24>(width, height, new Rgb24(200, 30, 30));
        using var stream = new MemoryStream();
        save(image, stream);
        return stream.ToArray();
    }
}
