namespace BookStore.Infrastructure.Storage;

public class StorageOptions
{
    public const string SectionName = "Storage";
    public const string LocalProvider = "Local";
    public const string R2Provider = "R2";

    /// <summary>Chọn cài đặt IFileStorage: "Local" hoặc "R2".</summary>
    public string Provider { get; set; } = LocalProvider;

    public LocalStorageOptions Local { get; set; } = new();
}
