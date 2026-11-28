using BookStore.Domain.Orders;

namespace BookStore.Application.Orders;

/// <summary>
/// Phần hoàn tác dùng chung khi một Order bị hủy hoặc hết hạn: trả kho và Coupon Release.
/// Chỉ gọi trong transaction của người gọi, sau khi đã khóa Order (<c>LockOrderForUpdateAsync</c>); không tự SaveChanges hay commit.
/// </summary>
public interface IOrderCompensation
{
    /// <summary>Trả kho theo từng dòng, sách theo BookId tăng dần; kể cả sách đã xóa mềm hay ngừng bán.</summary>
    Task RestoreStockAsync(IEnumerable<OrderItem> items, DateTime now, CancellationToken cancellationToken);

    /// <summary>Xóa CouponUsage của đơn và giảm UsedCount nguyên tử; chạy lặp không giảm hai lần.</summary>
    Task ReleaseCouponAsync(Order order, DateTime now, CancellationToken cancellationToken);
}
