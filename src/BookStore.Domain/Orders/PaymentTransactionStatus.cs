using System.Text.Json.Serialization;

namespace BookStore.Domain.Orders;

/// <summary>Kết quả của một Payment Attempt. Chỉ IPN (ticket khác) mới đổi từ <see cref="Pending"/>.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PaymentTransactionStatus
{
    Pending,
    Succeeded,
    Failed,
}
