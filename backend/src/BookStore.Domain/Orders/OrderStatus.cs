using System.Text.Json.Serialization;

namespace BookStore.Domain.Orders;

/// <summary>Trạng thái đơn hàng (PRD, "Order status flow"). Checkout COD chỉ tạo đơn <see cref="Processing"/>.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OrderStatus
{
    Pending,
    Processing,
    Shipping,
    Completed,
    Cancelled,
    Expired,
}
