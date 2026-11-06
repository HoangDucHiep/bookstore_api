namespace BookStore.Application.Common.Interfaces;

/// <summary>Lưu và xóa file người dùng tải lên; mọi service nghiệp vụ chỉ đi qua cổng này, không chạm disk hay cloud trực tiếp.</summary>
public interface IFileStorage
{
    /// <summary>Lưu nội dung dưới <paramref name="path"/> (vd "books/abc.webp") và trả URL công khai để truy cập file.</summary>
    Task<string> SaveAsync(string path, Stream content, string contentType, CancellationToken cancellationToken);

    /// <summary>Xóa file theo URL công khai đã được <see cref="SaveAsync"/> trả về; file không còn thì coi như đã xóa.</summary>
    Task DeleteAsync(string url, CancellationToken cancellationToken);
}
