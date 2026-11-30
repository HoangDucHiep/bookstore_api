using System.Reflection;
using System.Text.Json;
using BookStore.Domain.Locations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStore.Infrastructure.Persistence.Seed;

/// <summary>
/// Nạp 34 tỉnh/thành và các phường/xã (sau sáp nhập 07/2025) từ file JSON nhúng trong assembly.
/// Idempotent: thêm mã còn thiếu, đổi tên nếu khác, không bao giờ xóa (địa chỉ của user đang trỏ tới các mã này).
/// </summary>
public class AdministrativeUnitSeeder(AppDbContext db, ILogger<AdministrativeUnitSeeder> logger)
{
    public const string ResourceName = "vn-administrative-units.json";

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var data = await LoadAsync(cancellationToken);

        // Nạp toàn bộ mã hiện có một lần (~3.3k dòng) thay vì kiểm tra từng dòng.
        var provinces = await db.Provinces.ToDictionaryAsync(p => p.Code, cancellationToken);
        var wards = await db.Wards.ToDictionaryAsync(w => w.Code, cancellationToken);

        var newProvinces = new List<Province>();
        var newWards = new List<Ward>();
        foreach (var p in data.Provinces)
        {
            if (provinces.TryGetValue(p.Code, out var province))
            {
                if (province.Name != p.Name)
                    province.Rename(p.Name);
            }
            else
            {
                newProvinces.Add(Province.Create(p.Code, p.Name));
            }

            foreach (var w in p.Wards)
            {
                if (wards.TryGetValue(w.Code, out var ward))
                {
                    if (ward.Name != w.Name)
                        ward.Rename(w.Name);
                }
                else
                {
                    newWards.Add(Ward.Create(w.Code, w.Name, p.Code));
                }
            }
        }

        db.Provinces.AddRange(newProvinces);
        db.Wards.AddRange(newWards);
        var changed = await db.SaveChangesAsync(cancellationToken);
        if (changed > 0)
            logger.LogInformation(
                "Seed đơn vị hành chính: thêm {Provinces} tỉnh/thành, {Wards} phường/xã.", newProvinces.Count, newWards.Count);
    }

    private static async Task<AdministrativeUnitData> LoadAsync(CancellationToken cancellationToken)
    {
        await using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Không tìm thấy resource nhúng \"{ResourceName}\".");
        return await JsonSerializer.DeserializeAsync<AdministrativeUnitData>(
                   stream, new JsonSerializerOptions(JsonSerializerDefaults.Web), cancellationToken)
               ?? throw new InvalidOperationException("File đơn vị hành chính rỗng.");
    }

    private record AdministrativeUnitData(List<ProvinceData> Provinces);

    private record ProvinceData(string Code, string Name, List<WardData> Wards);

    private record WardData(string Code, string Name);
}
