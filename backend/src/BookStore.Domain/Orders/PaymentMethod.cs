using System.Text.Json.Serialization;

namespace BookStore.Domain.Orders;

/// <summary>Cách khách trả tiền: VNPay (trả trước online) hoặc COD (trả khi nhận hàng).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PaymentMethod
{
    VNPay,
    COD,
}
