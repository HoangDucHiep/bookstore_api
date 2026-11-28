namespace BookStore.Application.Stats;

/// <summary>Sách sắp hết là sách còn bán có tồn kho nhỏ hơn hoặc bằng <c>LowStockThreshold</c>; chỉ trả tối đa <c>LowStockLimit</c> sách, ít tồn nhất trước.</summary>
public record AdminStatsOverviewQuery(int LowStockThreshold = 5, int LowStockLimit = 10);
