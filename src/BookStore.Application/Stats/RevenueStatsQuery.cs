namespace BookStore.Application.Stats;

/// <summary>Khoảng ngày giờ Việt Nam [From, To] (cả hai đầu bao gồm), tối đa 366 ngày.</summary>
public record RevenueStatsQuery(DateOnly? From = null, DateOnly? To = null, RevenueGrouping GroupBy = RevenueGrouping.Day)
{
    public const int MaxRangeDays = 366;
}
