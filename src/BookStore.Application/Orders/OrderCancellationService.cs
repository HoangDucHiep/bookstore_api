using BookStore.Application.Catalog;
using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStore.Application.Orders;

/// <summary>
/// Hủy đơn (ORD-5, ORD-6). Một transaction: khóa Order → trả kho theo BookId tăng dần → Coupon Release → đổi trạng thái → email.
/// Khóa đơn trước hết nên hủy song song và admin chuyển trạng thái song song chạy tuần tự, người sau thấy trạng thái đã commit.
/// </summary>
public class OrderCancellationService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IEmailOutbox emailOutbox,
    ICatalogCache catalogCache,
    ILogger<OrderCancellationService> logger) : IOrderCancellationService
{
    private const string CancelledTemplate = "order-cancelled";

    public Task<OrderResponse> CancelMyOrderAsync(Guid orderId, CancelOrderRequest? request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Chưa đăng nhập.");
        return CancelAsync(orderId, userId, CancellationActor.Customer, request, cancellationToken);
    }

    public Task<OrderResponse> CancelAsAdminAsync(Guid orderId, CancelOrderRequest? request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            throw new UnauthorizedException("Chưa đăng nhập.");
        return CancelAsync(orderId, null, CancellationActor.Admin, request, cancellationToken);
    }

    private async Task<OrderResponse> CancelAsync(
        Guid orderId, Guid? ownerId, CancellationActor actor, CancelOrderRequest? request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var reason = string.IsNullOrWhiteSpace(request?.Reason)
            ? (actor == CancellationActor.Customer ? "Khách hàng hủy đơn." : "Quản trị viên hủy đơn.")
            : request.Reason.Trim();

        // Exception trước commit làm transaction bị dispose chưa commit = rollback toàn bộ.
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);

        var order = await db.LockOrderForUpdateAsync(orderId, ownerId, cancellationToken);
        var wasPaid = order.PaymentStatus == PaymentStatus.Paid;
        order.Cancel(actor, reason, now);

        foreach (var item in order.Items.OrderBy(i => i.BookId))
            await RestoreStockAsync(item, now, cancellationToken);

        await ReleaseCouponAsync(order, now, cancellationToken);

        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == order.UserId)
            .Select(u => new { u.Email, u.FullName })
            .SingleAsync(cancellationToken);
        EnqueueCancelledEmail(user.Email, user.FullName, order, wasPaid);

        await db.SaveChangesAsync(cancellationToken);
        // Không truyền token khi commit: hủy request đúng lúc này không được để lại trạng thái commit mập mờ.
        await transaction.CommitAsync(CancellationToken.None);

        InvalidateBookCache();
        return OrderResponse.From(order);
    }

    /// <summary>
    /// Một câu UPDATE nguyên tử cho mỗi sách, cố ý không lọc IsDeleted/IsDiscontinued: sách đã xóa hoặc ngừng bán sau khi đặt vẫn được trả kho.
    /// </summary>
    private async Task RestoreStockAsync(OrderItem item, DateTime now, CancellationToken cancellationToken)
    {
        var updated = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "Books" SET "Stock" = "Stock" + {item.Quantity}, "UpdatedAt" = {now} WHERE "Id" = {item.BookId}
            """, cancellationToken);
        if (updated != 1)
            throw new InvalidOperationException($"Không trả được kho cho sách {item.BookId}: sách không tồn tại.");
    }

    /// <summary>
    /// Xóa CouponUsage của đơn rồi mới giảm UsedCount, và chỉ khi thật sự xóa được một dòng: chạy lặp không bao giờ giảm hai lần.
    /// UsedCount > 0 là chốt chặn không âm; bỏ query filter để coupon đã bị xóa mềm vẫn được trả lượt.
    /// </summary>
    private async Task ReleaseCouponAsync(Order order, DateTime now, CancellationToken cancellationToken)
    {
        if (order.CouponId is not { } couponId)
            return;

        var deleted = await db.CouponUsages.Where(u => u.OrderId == order.Id).ExecuteDeleteAsync(cancellationToken);
        if (deleted == 0)
            return;

        await db.Coupons.IgnoreQueryFilters()
            .Where(c => c.Id == couponId && c.UsedCount > 0)
            .ExecuteUpdateAsync(s => s
                .SetProperty(c => c.UsedCount, c => c.UsedCount - 1)
                .SetProperty(c => c.UpdatedAt, now), cancellationToken);
    }

    private void EnqueueCancelledEmail(string email, string fullName, Order order, bool refundNeeded) =>
        emailOutbox.Enqueue(
            email,
            $"BookStore - Đơn hàng {order.OrderNumber} đã bị hủy",
            CancelledTemplate,
            new Dictionary<string, string>
            {
                ["FullName"] = fullName,
                ["OrderNumber"] = order.OrderNumber,
                ["Reason"] = order.CancelReason ?? "",
                ["RefundNote"] = refundNeeded
                    ? "Đơn đã thanh toán sẽ được hoàn tiền thủ công; chúng tôi sẽ liên hệ bạn."
                    : "Đơn chưa thanh toán nên bạn không bị trừ tiền.",
            });

    // Tồn kho đã đổi nên cache sách phải đọc lại; lỗi cache không được làm hỏng đơn đã hủy (cache tự hết hạn theo TTL).
    private void InvalidateBookCache()
    {
        try
        {
            catalogCache.Invalidate(CatalogCacheRegion.Books);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không invalidate được cache sách sau khi hủy đơn.");
        }
    }
}
