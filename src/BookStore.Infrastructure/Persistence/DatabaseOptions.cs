namespace BookStore.Infrastructure.Persistence;

/// <summary>Cấu hình migration tự động khi khởi động (<c>Database:AutoMigrate</c>); mặc định tắt.</summary>
public class DatabaseOptions
{
    public const string SectionName = "Database";

    public bool AutoMigrate { get; set; }
}
