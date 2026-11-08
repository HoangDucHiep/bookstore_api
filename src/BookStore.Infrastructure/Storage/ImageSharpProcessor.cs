using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace BookStore.Infrastructure.Storage;

public class ImageSharpProcessor : IImageProcessor
{
    public const int MaxLongSide = 1200;
    public const int ThumbnailLongSide = 300;

    // Chặn "decompression bomb": file nhỏ nhưng giải nén ra hàng chục triệu pixel (16 MP đủ cho ảnh bìa sách).
    private const long MaxPixels = 16_000_000;

    // Decode ảnh lớn tốn nhiều RAM/CPU nên chỉ cho vài ảnh xử lý cùng lúc; request còn lại chờ lượt.
    private static readonly SemaphoreSlim Gate = new(2, 2);

    public Task<ProcessedImage> ProcessAsync(byte[] content, CancellationToken cancellationToken) =>
        WithValidatedImageAsync(content, async (image, ct) =>
        {
            ResizeIfLarger(image, MaxLongSide);
            var main = await EncodeAsync(image, ct);

            ResizeIfLarger(image, ThumbnailLongSide);
            var thumbnail = await EncodeAsync(image, ct);
            return new ProcessedImage(main, thumbnail);
        }, cancellationToken);

    public Task<byte[]> ProcessSingleAsync(byte[] content, int maxLongSide, CancellationToken cancellationToken) =>
        WithValidatedImageAsync(content, async (image, ct) =>
        {
            ResizeIfLarger(image, maxLongSide);
            return await EncodeAsync(image, ct);
        }, cancellationToken);

    private static async Task<T> WithValidatedImageAsync<T>(
        byte[] content, Func<Image, CancellationToken, Task<T>> work, CancellationToken cancellationToken)
    {
        await Gate.WaitAsync(cancellationToken);
        try
        {
            var info = Image.Identify(content);
            if (info.Width * (long)info.Height > MaxPixels)
                throw Invalid("Kích thước ảnh quá lớn (tối đa 16 megapixel).");
            // Chủ ý từ chối ảnh động/nhiều khung hình thay vì lặng lẽ lấy khung đầu, vì ảnh bìa/avatar không cần động.
            if (info.FrameMetadataCollection.Count > 1)
                throw Invalid("Không hỗ trợ ảnh động hoặc ảnh nhiều khung hình.");

            using var image = Image.Load(content);
            image.Mutate(x => x.AutoOrient());
            // Bỏ metadata (EXIF có thể chứa vị trí GPS của người chụp).
            image.Metadata.ExifProfile = null;
            return await work(image, cancellationToken);
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or ImageFormatException)
        {
            throw Invalid("Không đọc được nội dung ảnh (file hỏng hoặc không phải ảnh).");
        }
        finally
        {
            Gate.Release();
        }
    }

    // Không phóng to ảnh nhỏ hơn giới hạn.
    private static void ResizeIfLarger(Image image, int longSide)
    {
        if (Math.Max(image.Width, image.Height) > longSide)
            image.Mutate(x => x.Resize(new ResizeOptions { Size = new Size(longSide, longSide), Mode = ResizeMode.Max }));
    }

    private static async Task<byte[]> EncodeAsync(Image image, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream();
        await image.SaveAsWebpAsync(stream, new WebpEncoder(), cancellationToken);
        return stream.ToArray();
    }

    private static ValidationException Invalid(string message) =>
        new(new Dictionary<string, string[]> { ["file"] = [message] });
}
