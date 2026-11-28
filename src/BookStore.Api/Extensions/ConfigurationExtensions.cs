namespace BookStore.Api.Extensions;

public static class ConfigurationExtensions
{
    /// <summary>Đọc danh sách chuỗi từ cấu hình (hỗ trợ cả dạng mảng JSON/env và chuỗi ngăn cách bởi dấu phẩy).</summary>
    public static string[] GetStringList(this IConfiguration config, string key)
    {
        var section = config.GetSection(key);
        var array = section.Get<string[]>();
        if (array is { Length: > 0 })
            return [.. array.Select(s => s.Trim()).Where(s => s.Length > 0)];

        var raw = section.Value;
        if (string.IsNullOrWhiteSpace(raw))
            return [];

        return [.. raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
    }
}
