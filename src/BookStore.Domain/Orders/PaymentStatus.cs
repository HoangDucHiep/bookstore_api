using System.Text.Json.Serialization;

namespace BookStore.Domain.Orders;

/// <summary>Tình trạng tiền của đơn: chưa trả, đã trả, hoặc đã hoàn (hoàn thủ công ngoài hệ thống).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PaymentStatus
{
    Unpaid,
    Paid,
    Refunded,
}
