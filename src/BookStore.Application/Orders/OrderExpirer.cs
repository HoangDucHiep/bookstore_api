using BookStore.Application.Catalog;
using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStore.Application.Orders;

/// <summary>
/// Hết hạn một đơn (ORD-7). Một transaction: khóa Order → kiểm tra lại điều kiện dưới khóa → Expired → trả kho theo BookId tăng dần
/// → Coupon Release → email. Kiểm tra lại dưới khóa nên đơn vừa được IPN trả tiền hoặc vừa bị hủy song song sẽ bị bỏ qua,
/// và chạy lặp không bao giờ hoàn kho hai lần.
/// </summary>
public class OrderExpirer(
    IAppDbContext db,
    IClock clock,
    IEmailOutbox emailOutbox,
    IOrderCompensation compensation,
    ICatalogCache catalogCache,
    ILogger<OrderExpirer> logger) : IOrderExpirer
{
    private const string ExpiredTemplate = "order-expired";

    public async Task<bool> ExpireAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;

        // Exception trước commit làm transaction bị dispose chưa commit = rollback toàn bộ.
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);

        Domain.Orders.Order order;
        try
        {
            order = await db.LockOrderForUpdateAsync(orderId, null, cancellationToken);
        }
        catch (NotFoundException)
        {
            return false;
        }

        if (!order.IsDueForExpiry(now))
            return false;

        order.Expire(now);
        await compensation.RestoreStockAsync(order.Items, now, cancellationToken);
        await compensation.ReleaseCouponAsync(order, now, cancellationToken);

        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == order.UserId)
            .Select(u => new { u.Email, u.FullName })
            .SingleAsync(cancellationToken);
        emailOutbox.Enqueue(
            user.Email,
            $"BookStore - Đơn hàng {order.OrderNumber} đã hết hạn thanh toán",
            ExpiredTemplate,
            new Dictionary<string, string>
            {
                ["FullName"] = user.FullName,
                ["OrderNumber"] = order.OrderNumber,
            });

        await db.SaveChangesAsync(cancellationToken);
        // Không truyền token khi commit: tắt app đúng lúc này không được để lại trạng thái commit mập mờ.
        await transaction.CommitAsync(CancellationToken.None);

        InvalidateBookCache();
        return true;
    }

    // Tồn kho đã đổi nên cache sách phải đọc lại; lỗi cache không được làm hỏng đơn đã hết hạn (cache tự hết hạn theo TTL).
    private void InvalidateBookCache()
    {
        try
        {
            catalogCache.Invalidate(CatalogCacheRegion.Books);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không invalidate được cache sách sau khi hết hạn đơn.");
        }
    }
}
