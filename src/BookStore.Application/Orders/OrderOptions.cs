namespace BookStore.Application.Orders;

/// <summary>Cấu hình đơn hàng (Order:PendingExpiryMinutes): số phút đơn VNPay Pending được giữ trước khi hết hạn.</summary>
public class OrderOptions
{
    public const string SectionName = "Order";
    public const int MaxPendingExpiryMinutes = 24 * 60;

    public int PendingExpiryMinutes { get; set; } = 15;
}
