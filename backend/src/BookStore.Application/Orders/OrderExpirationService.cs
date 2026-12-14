using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStore.Application.Orders;

/// <summary>
/// Chọn đơn VNPay Pending chưa trả tiền quá <c>ExpiresAt</c> theo lô (cũ nhất trước) và hết hạn từng đơn trong scope + transaction riêng,
/// nên một đơn lỗi không làm hỏng DbContext hay transaction của đơn khác. Đơn đã xử lý hoặc lỗi trong lượt này không được chọn lại,
/// để một đơn lỗi mãi không làm vòng lặp quay vô hạn; lượt sau sẽ thử lại.
/// </summary>
public class OrderExpirationService(
    IAppDbContext db,
    IClock clock,
    IServiceScopeFactory scopeFactory,
    IOptions<OrderOptions> options,
    ILogger<OrderExpirationService> logger) : IOrderExpirationService
{
    public async Task<int> ExpireDueOrdersAsync(CancellationToken cancellationToken)
    {
        var batchSize = options.Value.ExpiryJobBatchSize;
        var attempted = new List<Guid>();
        var expired = 0;

        while (true)
        {
            var now = clock.UtcNow;
            // Phải khớp Order.IsDueForExpiry; đơn đã chọn nhưng đổi trạng thái trước khi khóa sẽ bị OrderExpirer bỏ qua.
            var batch = await db.Orders.AsNoTracking()
                .Where(o => o.PaymentMethod == PaymentMethod.VNPay
                            && o.Status == OrderStatus.Pending
                            && o.PaymentStatus == PaymentStatus.Unpaid
                            && o.ExpiresAt <= now
                            && !attempted.Contains(o.Id))
                .OrderBy(o => o.ExpiresAt)
                .ThenBy(o => o.Id)
                .Select(o => o.Id)
                .Take(batchSize)
                .ToListAsync(cancellationToken);
            if (batch.Count == 0)
                return expired;

            foreach (var orderId in batch)
            {
                attempted.Add(orderId);
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var expirer = scope.ServiceProvider.GetRequiredService<IOrderExpirer>();
                    if (await expirer.ExpireAsync(orderId, cancellationToken))
                        expired++;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Không hết hạn được đơn {OrderId}, sẽ thử lại ở lượt sau", orderId);
                }
            }
        }
    }
}
