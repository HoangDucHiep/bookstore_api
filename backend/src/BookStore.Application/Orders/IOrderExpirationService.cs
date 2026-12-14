namespace BookStore.Application.Orders;

/// <summary>Một lượt quét của job hết hạn đơn: tìm đơn VNPay Pending quá hạn theo lô và hết hạn từng đơn.</summary>
public interface IOrderExpirationService
{
    /// <summary>Trả về số đơn đã chuyển sang Expired trong lượt này. Một đơn lỗi được log và bỏ qua, không chặn các đơn khác.</summary>
    Task<int> ExpireDueOrdersAsync(CancellationToken cancellationToken);
}
