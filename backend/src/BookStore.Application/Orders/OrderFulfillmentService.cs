using BookStore.Application.Catalog;
using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStore.Application.Orders;

/// <summary>Admin chuyển Processing → Shipping → Completed (ORD-6, PAY-5). Khóa Order trước nên mọi chuyển trạng thái/hủy song song chạy tuần tự.</summary>
public class OrderFulfillmentService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    ICatalogCache catalogCache,
    ILogger<OrderFulfillmentService> logger) : IOrderFulfillmentService
{
    public async Task<OrderResponse> ShipAsync(Guid orderId, CancellationToken cancellationToken)
    {
        EnsureSignedIn();
        var now = clock.UtcNow;

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        var order = await db.LockOrderForUpdateAsync(orderId, null, cancellationToken);
        order.MarkShipping(now);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(CancellationToken.None);
        return OrderResponse.From(order);
    }

    public async Task<OrderResponse> CompleteAsync(Guid orderId, CancellationToken cancellationToken)
    {
        EnsureSignedIn();
        var now = clock.UtcNow;

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        var order = await db.LockOrderForUpdateAsync(orderId, null, cancellationToken);
        // Complete chỉ chạy được từ Shipping và đổi sang Completed dưới khóa, nên SoldCount chỉ tăng đúng một lần cho mỗi đơn.
        order.Complete(now);

        // Theo BookId tăng dần; không lọc IsDeleted để sách đã xóa sau khi đặt vẫn được tính đã bán.
        foreach (var item in order.Items.OrderBy(i => i.BookId))
        {
            var updated = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "Books" SET "SoldCount" = "SoldCount" + {item.Quantity}, "UpdatedAt" = {now} WHERE "Id" = {item.BookId}
                """, cancellationToken);
            if (updated != 1)
                throw new InvalidOperationException($"Không cập nhật được SoldCount cho sách {item.BookId}: sách không tồn tại.");
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(CancellationToken.None);

        try
        {
            catalogCache.Invalidate(CatalogCacheRegion.Books);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không invalidate được cache sách sau khi hoàn tất đơn.");
        }

        return OrderResponse.From(order);
    }

    private void EnsureSignedIn()
    {
        if (currentUser.UserId is null)
            throw new UnauthorizedException("Chưa đăng nhập.");
    }
}
