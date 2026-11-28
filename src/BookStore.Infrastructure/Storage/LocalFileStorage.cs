using BookStore.Application.Common.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace BookStore.Infrastructure.Storage;

/// <summary>Lưu file lên đĩa dưới <see cref="RootPath"/>; API phục vụ thư mục này tại <see cref="PublicBasePath"/>.</summary>
public class LocalFileStorage : IFileStorage
{
    public const string PublicBasePath = "/uploads";

    public LocalFileStorage(IOptions<StorageOptions> options, IHostEnvironment environment)
    {
        // Bỏ dấu phân cách cuối để phép kiểm tra tiền tố trong Resolve không sai khi cấu hình là "uploads/".
        RootPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(options.Value.Local.Path, environment.ContentRootPath));
        Directory.CreateDirectory(RootPath);
    }

    public string RootPath { get; }

    public async Task<string> SaveAsync(string path, Stream content, string contentType, CancellationToken cancellationToken)
    {
        var fullPath = Resolve(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var created = false;
        try
        {
            await using var file = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            created = true;
            await content.CopyToAsync(file, cancellationToken);
        }
        catch
        {
            // Không để lại file ghi dở; chỉ xóa file do chính lần ghi này tạo ra.
            if (created)
                File.Delete(fullPath);
            throw;
        }
        return $"{PublicBasePath}/{path.Replace('\\', '/').TrimStart('/')}";
    }

    public Task DeleteAsync(string url, CancellationToken cancellationToken)
    {
        if (!url.StartsWith(PublicBasePath + "/", StringComparison.Ordinal))
            throw new ArgumentException("URL không thuộc storage local.", nameof(url));

        // File đã mất thì File.Delete không ném lỗi: xóa lặp lại là hợp lệ.
        File.Delete(Resolve(url[(PublicBasePath.Length + 1)..]));
        return Task.CompletedTask;
    }

    // Chặn path traversal: đường dẫn sau khi chuẩn hóa phải nằm trong thư mục gốc.
    private string Resolve(string relativePath)
    {
        var full = Path.GetFullPath(relativePath, RootPath);
        if (!full.StartsWith(RootPath + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new ArgumentException("Đường dẫn file không hợp lệ.", nameof(relativePath));
        return full;
    }
}
