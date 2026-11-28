namespace BookStore.Infrastructure.Storage;

public class StorageOptions
{
    public const string SectionName = "Storage";
    public const string LocalProvider = "Local";

    /// <summary>Chọn cài đặt IFileStorage; hiện chỉ có "Local".</summary>
    public string Provider { get; set; } = LocalProvider;

    public LocalStorageOptions Local { get; set; } = new();
}
