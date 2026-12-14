namespace BookStore.Infrastructure.Storage;

public class LocalStorageOptions
{
    /// <summary>Thư mục lưu file; đường dẫn tương đối được tính từ content root của API.</summary>
    public string Path { get; set; } = "uploads";
}
