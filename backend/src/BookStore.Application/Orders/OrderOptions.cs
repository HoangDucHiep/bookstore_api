namespace BookStore.Application.Orders;

/// <summary>Cấu hình đơn hàng (Order:PendingExpiryMinutes): số phút đơn VNPay Pending được giữ trước khi hết hạn.</summary>
public class OrderOptions
{
    public const string SectionName = "Order";
    public const int MaxPendingExpiryMinutes = 24 * 60;
    public const int MaxExpiryJobBatchSize = 500;

    public int PendingExpiryMinutes { get; set; } = 15;

    /// <summary>Chu kỳ chạy job hết hạn đơn (Order:ExpiryJobIntervalSeconds), mặc định 60 giây (ORD-7).</summary>
    public double ExpiryJobIntervalSeconds { get; set; } = 60;

    /// <summary>Số đơn tối đa lấy ra mỗi lô (Order:ExpiryJobBatchSize); job lặp lô tiếp theo tới khi hết đơn quá hạn.</summary>
    public int ExpiryJobBatchSize { get; set; } = 50;
}
