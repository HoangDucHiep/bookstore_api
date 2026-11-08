namespace BookStore.Application.Common.Interfaces;

/// <summary>Decode ảnh đã qua kiểm tra magic bytes, rồi tạo ảnh chính và thumbnail dạng WebP.</summary>
public interface IImageProcessor
{
    /// <summary>Ném <see cref="Exceptions.ValidationException"/> nếu nội dung không decode được thành ảnh.</summary>
    Task<ProcessedImage> ProcessAsync(byte[] content, CancellationToken cancellationToken);

    /// <summary>Decode ảnh đã qua kiểm tra magic bytes, resize cạnh dài tối đa <paramref name="maxLongSide"/> và mã hóa WebP.</summary>
    Task<byte[]> ProcessSingleAsync(byte[] content, int maxLongSide, CancellationToken cancellationToken);
}

/// <summary>Hai biến thể WebP của một ảnh đã xử lý.</summary>
public record ProcessedImage(byte[] Main, byte[] Thumbnail);
