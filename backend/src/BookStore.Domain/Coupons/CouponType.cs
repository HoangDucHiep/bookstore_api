using System.Text.Json.Serialization;

namespace BookStore.Domain.Coupons;

/// <summary>Loại giảm giá: theo phần trăm subtotal hoặc số tiền cố định (VND).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CouponType
{
    Percent,
    FixedAmount,
}
