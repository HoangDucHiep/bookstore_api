namespace BookStore.Application.Stats;

/// <summary>
/// Quy đổi giữa UTC và ngày theo giờ Việt Nam (UTC+7 cố định, không có giờ mùa hè) cho thống kê.
/// Khoảng ngày [from, to] tính theo ngày Việt Nam: bao gồm 00:00 của <c>from</c>, loại trừ 00:00 của ngày sau <c>to</c>.
/// </summary>
public static class VietnamTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(7);

    /// <summary>Thời điểm UTC của 00:00 giờ Việt Nam của ngày <paramref name="date"/>.</summary>
    public static DateTime StartOfDayUtc(DateOnly date) =>
        DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue) - Offset, DateTimeKind.Utc);

    /// <summary>Ngày (giờ Việt Nam) chứa thời điểm UTC <paramref name="utc"/>.</summary>
    public static DateOnly ToLocalDate(DateTime utc) => DateOnly.FromDateTime(utc + Offset);
}
