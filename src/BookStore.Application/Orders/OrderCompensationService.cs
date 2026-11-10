using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStore.Application.Orders;

public class OrderCompensationService(IAppDbContext db, ILogger<OrderCompensationService> logger) : IOrderCompensation
{
    /// <summary>
    /// Một câu UPDATE nguyên tử cho mỗi sách, cố ý không lọc IsDeleted/IsDiscontinued: sách đã xóa hoặc ngừng bán sau khi đặt vẫn được trả kho.
    /// </summary>
    public async Task RestoreStockAsync(IEnumerable<OrderItem> items, DateTime now, CancellationToken cancellationToken)
    {
        foreach (var item in items.OrderBy(i => i.BookId))
        {
            var updated = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "Books" SET "Stock" = "Stock" + {item.Quantity}, "UpdatedAt" = {now} WHERE "Id" = {item.BookId}
                """, cancellationToken);
            if (updated != 1)
                throw new InvalidOperationException($"Không trả được kho cho sách {item.BookId}: sách không tồn tại.");
        }
    }

    /// <summary>
    /// Xóa CouponUsage của đơn rồi mới giảm UsedCount, và chỉ khi thật sự xóa được một dòng: chạy lặp không bao giờ giảm hai lần.
    /// UsedCount > 0 là chốt chặn không âm; bỏ query filter để coupon đã bị xóa mềm vẫn được trả lượt.
    /// </summary>
    public async Task ReleaseCouponAsync(Order order, DateTime now, CancellationToken cancellationToken)
    {
        if (order.CouponId is not { } couponId)
            return;

        var deleted = await db.CouponUsages.Where(u => u.OrderId == order.Id).ExecuteDeleteAsync(cancellationToken);
        if (deleted == 0)
            return;

        var decremented = await db.Coupons.IgnoreQueryFilters()
            .Where(c => c.Id == couponId && c.UsedCount > 0)
            .ExecuteUpdateAsync(s => s
                .SetProperty(c => c.UsedCount, c => c.UsedCount - 1)
                .SetProperty(c => c.UpdatedAt, now), cancellationToken);

        // Có CouponUsage nhưng bộ đếm đã là 0 nghĩa là số liệu bị lệch từ trước; không được để âm, chỉ cảnh báo để điều tra.
        if (decremented == 0)
            logger.LogWarning(
                "Coupon {CouponId} có UsedCount = 0 khi trả lượt của đơn {OrderId}: bộ đếm có thể đã lệch.", couponId, order.Id);
    }
}
