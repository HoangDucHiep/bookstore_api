namespace BookStore.Application.Stats;

/// <summary>
/// Sinh danh sách bucket liên tục cho khoảng ngày Việt Nam để điền 0 vào bucket không có đơn.
/// Bucket được định danh bằng ngày bắt đầu: chính ngày đó (Day) hoặc mùng 1 của tháng (Month).
/// </summary>
public static class RevenueBuckets
{
    public static DateOnly StartOf(DateOnly date, RevenueGrouping grouping) =>
        grouping == RevenueGrouping.Month ? new DateOnly(date.Year, date.Month, 1) : date;

    public static IReadOnlyList<DateOnly> Enumerate(DateOnly from, DateOnly to, RevenueGrouping grouping)
    {
        var buckets = new List<DateOnly>();
        for (var current = StartOf(from, grouping); current <= to;
             current = grouping == RevenueGrouping.Month ? current.AddMonths(1) : current.AddDays(1))
            buckets.Add(current);
        return buckets;
    }

    public static IReadOnlyList<RevenuePointResponse> ZeroFill(
        DateOnly from, DateOnly to, RevenueGrouping grouping, IReadOnlyDictionary<DateOnly, (decimal Revenue, int OrderCount)> found) =>
        Enumerate(from, to, grouping)
            .Select(b => found.TryGetValue(b, out var v)
                ? new RevenuePointResponse(b, v.Revenue, v.OrderCount)
                : new RevenuePointResponse(b, 0, 0))
            .ToList();
}
