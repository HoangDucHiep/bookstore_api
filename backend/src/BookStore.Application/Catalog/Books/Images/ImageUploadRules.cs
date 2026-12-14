using BookStore.Application.Common.Exceptions;

namespace BookStore.Application.Catalog.Books.Images;

/// <summary>Kiểm tra file ảnh tải lên chỉ dựa vào nội dung (kích thước + magic bytes), không tin tên file hay Content-Type.</summary>
public static class ImageUploadRules
{
    public const int MaxBytes = 5 * 1024 * 1024;

    private const string FieldName = "file";

    /// <summary>Đọc tối đa <see cref="MaxBytes"/> + 1 byte để từ chối sớm file quá lớn mà không nạp cả file vào bộ nhớ.</summary>
    public static async Task<byte[]> ReadValidatedAsync(Stream content, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > MaxBytes)
                throw Invalid("Ảnh vượt quá 5 MB.");
        }

        var bytes = buffer.ToArray();
        if (bytes.Length == 0)
            throw Invalid("File ảnh rỗng.");
        if (!HasSupportedSignature(bytes))
            throw Invalid("Chỉ chấp nhận ảnh JPEG, PNG hoặc WebP.");
        return bytes;
    }

    public static bool HasSupportedSignature(ReadOnlySpan<byte> bytes) =>
        IsJpeg(bytes) || IsPng(bytes) || IsWebp(bytes);

    private static bool IsJpeg(ReadOnlySpan<byte> b) => b.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF });

    private static bool IsPng(ReadOnlySpan<byte> b) =>
        b.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });

    // WebP là container RIFF: "RIFF" + 4 byte kích thước + "WEBP".
    private static bool IsWebp(ReadOnlySpan<byte> b) =>
        b.Length >= 12 && b[..4].SequenceEqual("RIFF"u8) && b.Slice(8, 4).SequenceEqual("WEBP"u8);

    private static ValidationException Invalid(string message) =>
        new(new Dictionary<string, string[]> { [FieldName] = [message] });
}
