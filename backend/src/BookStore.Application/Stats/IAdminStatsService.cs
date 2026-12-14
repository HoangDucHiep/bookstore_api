namespace BookStore.Application.Stats;

/// <summary>Thống kê chỉ đọc cho Admin dashboard.</summary>
public interface IAdminStatsService
{
    Task<AdminStatsOverviewResponse> GetOverviewAsync(AdminStatsOverviewQuery query, CancellationToken cancellationToken);
    Task<RevenueStatsResponse> GetRevenueAsync(RevenueStatsQuery query, CancellationToken cancellationToken);
    Task<IReadOnlyList<TopBookResponse>> GetTopBooksAsync(TopBooksQuery query, CancellationToken cancellationToken);
}
