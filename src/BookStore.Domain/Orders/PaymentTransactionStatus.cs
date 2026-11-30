using System.Text.Json.Serialization;

namespace BookStore.Domain.Orders;

/// <summary>
/// Kết quả của một Payment Attempt. Chỉ IPN mới chốt <see cref="Succeeded"/>/<see cref="Failed"/> từ <see cref="Pending"/>.
/// <see cref="Expired"/> do job dọn dẹp đặt cho attempt treo quá lâu (chưa có kết quả); IPN đến muộn vẫn xử lý như Pending (ADR 0001).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PaymentTransactionStatus
{
    Pending,
    Succeeded,
    Failed,
    Expired,
}
