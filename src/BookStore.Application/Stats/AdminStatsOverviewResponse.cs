namespace BookStore.Application.Stats;

/// <summary>Tổng quan: doanh thu (theo <see cref="RevenueRules"/>), số đơn mọi trạng thái (kể cả 0), số Customer và sách sắp hết.</summary>
public record AdminStatsOverviewResponse(
    decimal TotalRevenue,
    IReadOnlyList<OrderStatusCountResponse> OrdersByStatus,
    int TotalCustomers,
    int LowStockThreshold,
    IReadOnlyList<LowStockBookResponse> LowStockBooks);
