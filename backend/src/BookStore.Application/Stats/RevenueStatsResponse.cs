namespace BookStore.Application.Stats;

/// <summary>Doanh thu theo bucket trong khoảng ngày; bucket không có đơn vẫn xuất hiện với giá trị 0.</summary>
public record RevenueStatsResponse(
    DateOnly From, DateOnly To, RevenueGrouping GroupBy, decimal TotalRevenue, IReadOnlyList<RevenuePointResponse> Points);
