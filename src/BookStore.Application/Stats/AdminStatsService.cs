using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Orders;
using BookStore.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Stats;

public class AdminStatsService(IAppDbContext db) : IAdminStatsService
{
    public async Task<AdminStatsOverviewResponse> GetOverviewAsync(AdminStatsOverviewQuery query, CancellationToken cancellationToken)
    {
        var revenue = await db.Orders.AsNoTracking().WhereRevenue()
            .SumAsync(o => (decimal?)o.Total, cancellationToken) ?? 0;

        var counts = await db.Orders.AsNoTracking()
            .GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var byStatus = Enum.GetValues<OrderStatus>()
            .Select(s => new OrderStatusCountResponse(s, counts.FirstOrDefault(c => c.Status == s)?.Count ?? 0))
            .ToList();

        var customers = await db.Users.AsNoTracking().CountAsync(u => u.Role == UserRole.Customer, cancellationToken);

        // Query filter của Book đã loại sách xóa mềm; sách ngừng bán không cần nhập thêm nên bị loại.
        var lowStock = await db.Books.AsNoTracking()
            .Where(b => !b.IsDiscontinued && b.Stock <= query.LowStockThreshold)
            .OrderBy(b => b.Stock).ThenBy(b => b.Title).ThenBy(b => b.Id)
            .Take(query.LowStockLimit)
            .Select(b => new LowStockBookResponse(b.Id, b.Title, b.Slug, b.Stock))
            .ToListAsync(cancellationToken);

        return new AdminStatsOverviewResponse(revenue, byStatus, customers, query.LowStockThreshold, lowStock);
    }

    public async Task<RevenueStatsResponse> GetRevenueAsync(RevenueStatsQuery query, CancellationToken cancellationToken)
    {
        var from = query.From!.Value;
        var to = query.To!.Value;
        // [00:00 VN của from, 00:00 VN của ngày sau to): bao gồm đầu, loại trừ cuối.
        var startUtc = VietnamTime.StartOfDayUtc(from);
        var endUtc = VietnamTime.StartOfDayUtc(to.AddDays(1));

        var local = db.Orders.AsNoTracking().WhereRevenue()
            .Where(o => o.PaidAt >= startUtc && o.PaidAt < endUtc)
            .Select(o => new { Local = o.PaidAt!.Value.AddHours(VietnamTime.Offset.TotalHours), o.Total });

        var rows = query.GroupBy == RevenueGrouping.Month
            ? (await local
                .GroupBy(x => new { x.Local.Year, x.Local.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, Revenue = g.Sum(x => x.Total), Count = g.Count() })
                .ToListAsync(cancellationToken))
                .ToDictionary(r => new DateOnly(r.Year, r.Month, 1), r => (r.Revenue, r.Count))
            : (await local
                .GroupBy(x => x.Local.Date)
                .Select(g => new { Day = g.Key, Revenue = g.Sum(x => x.Total), Count = g.Count() })
                .ToListAsync(cancellationToken))
                .ToDictionary(r => DateOnly.FromDateTime(r.Day), r => (r.Revenue, r.Count));

        var points = RevenueBuckets.ZeroFill(from, to, query.GroupBy, rows);
        return new RevenueStatsResponse(from, to, query.GroupBy, points.Sum(p => p.Revenue), points);
    }

    public async Task<IReadOnlyList<TopBookResponse>> GetTopBooksAsync(TopBooksQuery query, CancellationToken cancellationToken) =>
        await db.Books.AsNoTracking()
            .Where(b => b.SoldCount > 0)
            .OrderByDescending(b => b.SoldCount).ThenBy(b => b.Title).ThenBy(b => b.Id)
            .Take(query.Limit)
            .Select(b => new TopBookResponse(b.Id, b.Title, b.Slug, b.SoldCount))
            .ToListAsync(cancellationToken);
}
