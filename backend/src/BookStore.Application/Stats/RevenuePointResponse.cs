namespace BookStore.Application.Stats;

/// <summary>Doanh thu của một bucket: <c>Period</c> là ngày đó (Day) hoặc mùng 1 của tháng (Month), theo giờ Việt Nam.</summary>
public record RevenuePointResponse(DateOnly Period, decimal Revenue, int OrderCount);
