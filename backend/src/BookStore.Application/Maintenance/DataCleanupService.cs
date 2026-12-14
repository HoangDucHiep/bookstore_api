using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Email;
using BookStore.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStore.Application.Maintenance;

/// <summary>
/// Dọn dữ liệu cũ không ai dọn. Mỗi nhóm chạy độc lập theo lô (chọn tối đa BatchSize Id rồi xóa/cập nhật theo Id, lặp tới khi hết),
/// nên một nhóm lỗi chỉ bị log và các nhóm còn lại vẫn chạy. Điều kiện chọn luôn dựa trên thời gian nên chạy lặp không gây sai dữ liệu.
/// </summary>
public class DataCleanupService(
    IAppDbContext db,
    IClock clock,
    IFileStorage storage,
    IOptions<DataCleanupOptions> options,
    ILogger<DataCleanupService> logger) : IDataCleanupService
{
    private DataCleanupOptions Options => options.Value;

    public async Task<DataCleanupResult> CleanAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        return new DataCleanupResult(
            await RunAsync("RefreshTokens", () => CleanRefreshTokensAsync(now, cancellationToken)),
            await RunAsync("EmailTokens", () => CleanEmailTokensAsync(now, cancellationToken)),
            await RunAsync("SentEmails", () => CleanSentEmailsAsync(now, cancellationToken)),
            await RunAsync("FailedEmails", () => CleanFailedEmailsAsync(now, cancellationToken)),
            await RunAsync("Books", () => CleanDeletedBooksAsync(now, cancellationToken)),
            await RunAsync("Coupons", () => CleanDeletedCouponsAsync(now, cancellationToken)),
            await RunAsync("StalePayments", () => ExpireStalePaymentsAsync(now, cancellationToken)));
    }

    // Lỗi của một nhóm không được chặn các nhóm khác; OperationCanceledException (tắt app) thì cho thoát.
    private async Task<int> RunAsync(string category, Func<Task<int>> clean)
    {
        try
        {
            return await clean();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Dọn dữ liệu nhóm {Category} gặp lỗi, sẽ thử lại ở lượt sau", category);
            return 0;
        }
    }

    // Chỉ xóa token đã HẾT HẠN. Token bị thu hồi/thay thế nhưng chưa hết hạn phải giữ lại: ADR 0002 dùng dòng đó
    // để phát hiện token cũ bị dùng lại và thu hồi toàn bộ phiên của user.
    private Task<int> CleanRefreshTokensAsync(DateTime now, CancellationToken cancellationToken)
    {
        var cutoff = now.AddDays(-Options.TokenRetentionDays);
        return DeleteInBatchesAsync(
            db.RefreshTokens.Where(t => t.ExpiresAt < cutoff).Select(t => t.Id),
            ids => db.RefreshTokens.Where(t => ids.Contains(t.Id)).ExecuteDeleteAsync(cancellationToken),
            cancellationToken);
    }

    private Task<int> CleanEmailTokensAsync(DateTime now, CancellationToken cancellationToken)
    {
        var cutoff = now.AddDays(-Options.TokenRetentionDays);
        return DeleteInBatchesAsync(
            db.EmailTokens.Where(t => t.ExpiresAt < cutoff || t.UsedAt < cutoff).Select(t => t.Id),
            ids => db.EmailTokens.Where(t => ids.Contains(t.Id)).ExecuteDeleteAsync(cancellationToken),
            cancellationToken);
    }

    private Task<int> CleanSentEmailsAsync(DateTime now, CancellationToken cancellationToken)
    {
        var cutoff = now.AddDays(-Options.OutboxSentRetentionDays);
        return DeleteInBatchesAsync(
            db.EmailOutbox.Where(e => e.Status == EmailStatus.Sent && e.SentAt < cutoff).Select(e => e.Id),
            ids => db.EmailOutbox.Where(e => ids.Contains(e.Id)).ExecuteDeleteAsync(cancellationToken),
            cancellationToken);
    }

    // Email Failed không có SentAt; ScheduledAt chính là thời điểm thử gửi cuối cùng (lần thất bại thứ 5 không dời lịch nữa).
    private Task<int> CleanFailedEmailsAsync(DateTime now, CancellationToken cancellationToken)
    {
        var cutoff = now.AddDays(-Options.OutboxFailedRetentionDays);
        return DeleteInBatchesAsync(
            db.EmailOutbox.Where(e => e.Status == EmailStatus.Failed && e.ScheduledAt < cutoff).Select(e => e.Id),
            ids => db.EmailOutbox.Where(e => ids.Contains(e.Id)).ExecuteDeleteAsync(cancellationToken),
            cancellationToken);
    }

    // Book/Coupon xóa mềm bị bộ lọc truy vấn ẩn nên phải IgnoreQueryFilters. Chỉ xóa hẳn khi không còn dòng nào tham chiếu
    // bằng FK Restrict (OrderItems, Reviews, Orders, CouponUsages): các dòng đó là lịch sử cần giữ.
    private async Task<int> CleanDeletedBooksAsync(DateTime now, CancellationToken cancellationToken)
    {
        var cutoff = now.AddDays(-Options.SoftDeleteRetentionDays);
        var total = 0;
        while (true)
        {
            var ids = await db.Books.IgnoreQueryFilters()
                .Where(b => b.IsDeleted && b.DeletedAt < cutoff
                            && !db.OrderItems.Any(i => i.BookId == b.Id)
                            && !db.Reviews.IgnoreQueryFilters().Any(r => r.BookId == b.Id))
                .OrderBy(b => b.Id)
                .Select(b => b.Id)
                .Take(Options.BatchSize)
                .ToListAsync(cancellationToken);
            if (ids.Count == 0)
                return total;

            List<string> fileUrls;
            await using (var transaction = await db.BeginTransactionAsync(cancellationToken))
            {
                var images = await db.BookImages.IgnoreQueryFilters()
                    .Where(i => ids.Contains(i.BookId))
                    .Select(i => new { i.Url, i.ThumbnailUrl })
                    .ToListAsync(cancellationToken);
                fileUrls = images.SelectMany(i => new[] { i.Url, i.ThumbnailUrl }).ToList();

                // CartItems và WishlistItems tham chiếu Book bằng Restrict nên phải xóa trước; BookAuthors, BookImages tự cascade.
                await db.CartItems.IgnoreQueryFilters().Where(i => ids.Contains(i.BookId)).ExecuteDeleteAsync(cancellationToken);
                await db.WishlistItems.IgnoreQueryFilters().Where(i => ids.Contains(i.BookId)).ExecuteDeleteAsync(cancellationToken);
                var deleted = await db.Books.IgnoreQueryFilters().Where(b => ids.Contains(b.Id)).ExecuteDeleteAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                total += deleted;
            }

            // Xóa file sau khi commit: nếu xóa file lỗi thì chỉ mồ côi file, không mất dữ liệu (AGENTS 5.5).
            await DeleteFilesBestEffortAsync(fileUrls);

            if (ids.Count < Options.BatchSize)
                return total;
        }
    }

    private Task<int> CleanDeletedCouponsAsync(DateTime now, CancellationToken cancellationToken)
    {
        var cutoff = now.AddDays(-Options.SoftDeleteRetentionDays);
        return DeleteInBatchesAsync(
            db.Coupons.IgnoreQueryFilters()
                .Where(c => c.IsDeleted && c.DeletedAt < cutoff
                            && !db.Orders.Any(o => o.CouponId == c.Id)
                            && !db.CouponUsages.Any(u => u.CouponId == c.Id))
                .Select(c => c.Id),
            ids => db.Coupons.IgnoreQueryFilters().Where(c => ids.Contains(c.Id)).ExecuteDeleteAsync(cancellationToken),
            cancellationToken);
    }

    // Attempt Pending quá cũ mà đơn đã Paid/Expired/Cancelled... sẽ không bao giờ có kết quả nữa nên đánh dấu Expired.
    // Dùng ExecuteUpdate thay vì method domain vì cập nhật theo lô, không cần nạp entity; điều kiện Status == Pending
    // nằm ngay trong câu UPDATE nên không ghi đè attempt vừa được IPN chốt. Attempt của đơn còn chờ thanh toán thì giữ nguyên.
    private async Task<int> ExpireStalePaymentsAsync(DateTime now, CancellationToken cancellationToken)
    {
        var cutoff = now.AddHours(-Options.StalePaymentHours);
        var total = 0;
        while (true)
        {
            var ids = await db.PaymentTransactions
                .Where(p => p.Status == PaymentTransactionStatus.Pending && p.CreatedAt < cutoff
                            && !db.Orders.Any(o => o.Id == p.OrderId
                                                   && o.Status == OrderStatus.Pending
                                                   && o.PaymentStatus == PaymentStatus.Unpaid))
                .OrderBy(p => p.Id)
                .Select(p => p.Id)
                .Take(Options.BatchSize)
                .ToListAsync(cancellationToken);
            if (ids.Count == 0)
                return total;

            total += await db.PaymentTransactions
                .Where(p => ids.Contains(p.Id) && p.Status == PaymentTransactionStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PaymentTransactionStatus.Expired), cancellationToken);

            if (ids.Count < Options.BatchSize)
                return total;
        }
    }

    // Vòng lặp chung: chọn tối đa BatchSize Id, xóa theo Id, dừng khi lô cuối chưa đầy hoặc không xóa được dòng nào.
    private async Task<int> DeleteInBatchesAsync(
        IQueryable<Guid> eligibleIds, Func<List<Guid>, Task<int>> deleteByIds, CancellationToken cancellationToken)
    {
        var total = 0;
        while (true)
        {
            var ids = await eligibleIds.OrderBy(id => id).Take(Options.BatchSize).ToListAsync(cancellationToken);
            if (ids.Count == 0)
                return total;

            var deleted = await deleteByIds(ids);
            total += deleted;
            if (ids.Count < Options.BatchSize || deleted == 0)
                return total;
        }
    }

    private async Task DeleteFilesBestEffortAsync(IEnumerable<string> urls)
    {
        foreach (var url in urls)
        {
            try
            {
                await storage.DeleteAsync(url, CancellationToken.None);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Không xóa được file ảnh {Url} trên storage", url);
            }
        }
    }
}
