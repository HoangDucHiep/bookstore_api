namespace BookStore.Infrastructure.Caching;

public class CatalogCacheOptions
{
    public const string SectionName = "CatalogCache";

    /// <summary>Thời gian hết hạn tuyệt đối cho cache danh mục và sách nổi bật (mặc định 5 phút).</summary>
    public TimeSpan Expiration { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Số entry tối đa của cache catalog (mặc định 1000); vượt quá thì entry mới bị bỏ qua, không bao giờ tăng vô hạn.</summary>
    public int MaxEntries { get; set; } = 1000;
}
