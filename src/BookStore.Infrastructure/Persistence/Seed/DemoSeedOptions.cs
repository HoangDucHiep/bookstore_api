namespace BookStore.Infrastructure.Persistence.Seed;

/// <summary>Cấu hình seed dữ liệu demo (<c>DemoSeed</c>). Mặc định tắt để không ảnh hưởng test hay production.</summary>
public class DemoSeedOptions
{
    public const string SectionName = "DemoSeed";

    public bool Enabled { get; set; }

    /// <summary>Email tài khoản khách hàng demo; để trống cùng mật khẩu thì bỏ qua bước tạo user demo.</summary>
    public string? CustomerEmail { get; set; }

    public string? CustomerPassword { get; set; }

    public string CustomerFullName { get; set; } = "Demo Customer";
}
