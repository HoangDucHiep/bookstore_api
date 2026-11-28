namespace BookStore.Application.Orders;

/// <summary>Phí ship cố định (Shipping:Fee), miễn phí khi tạm tính sau giảm đạt ngưỡng (Shipping:FreeThreshold). Đơn vị VND.</summary>
public class ShippingOptions
{
    public const string SectionName = "Shipping";

    public decimal Fee { get; set; } = 30_000m;

    public decimal FreeThreshold { get; set; } = 300_000m;
}
