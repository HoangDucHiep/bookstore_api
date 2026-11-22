using BookStore.Application.Catalog;
using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Locations;

// Cố ý trả toàn bộ danh sách không phân trang: dữ liệu tham chiếu nhỏ và có giới hạn (34 tỉnh, vài trăm phường/xã mỗi tỉnh).
public class LocationService(IAppDbContext db, ICatalogCache cache) : ILocationService
{
    public Task<IReadOnlyList<LocationResponse>> ListProvincesAsync(CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync<IReadOnlyList<LocationResponse>>(
            CatalogCacheRegion.Locations,
            "provinces",
            async ct => await db.Provinces.AsNoTracking()
                .OrderBy(p => p.Name).ThenBy(p => p.Code)
                .Select(p => new LocationResponse(p.Code, p.Name))
                .ToListAsync(ct),
            cancellationToken);

    public Task<IReadOnlyList<LocationResponse>> ListWardsAsync(string provinceCode, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync<IReadOnlyList<LocationResponse>>(
            CatalogCacheRegion.Locations,
            $"wards:{provinceCode}",
            async ct =>
            {
                // Mã tỉnh không tồn tại ném lỗi nên không được cache: người gọi ẩn danh không tạo được key rác.
                if (!await db.Provinces.AnyAsync(p => p.Code == provinceCode, ct))
                    throw new NotFoundException("Không tìm thấy tỉnh/thành.");

                return await db.Wards.AsNoTracking()
                    .Where(w => w.ProvinceCode == provinceCode)
                    .OrderBy(w => w.Name).ThenBy(w => w.Code)
                    .Select(w => new LocationResponse(w.Code, w.Name))
                    .ToListAsync(ct);
            },
            cancellationToken);
}
