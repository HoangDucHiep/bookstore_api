using System.Text.Json.Serialization;

namespace BookStore.Application.Stats;

/// <summary>Cách gom doanh thu: theo ngày hoặc theo tháng (giờ Việt Nam).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RevenueGrouping
{
    Day,
    Month,
}
