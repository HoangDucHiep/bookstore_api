using System.Globalization;

namespace BookStore.Application.Orders;

/// <summary>Mã đơn <c>BK{yyyyMMdd theo giờ VN}-{NNNN}</c> (PRD ORD-3c); số thứ tự rộng hơn 4 chữ số thì giữ nguyên, không cắt.</summary>
public static class OrderNumberFormat
{
    // Việt Nam không có giờ mùa hè nên UTC+7 cố định, không phụ thuộc dữ liệu time zone của hệ điều hành.
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    public static DateOnly VietnamDate(DateTime utcNow) => DateOnly.FromDateTime(utcNow.Add(VietnamOffset));

    public static string Format(DateOnly vietnamDate, int sequence) =>
        $"BK{vietnamDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}-{sequence.ToString("D4", CultureInfo.InvariantCulture)}";
}
