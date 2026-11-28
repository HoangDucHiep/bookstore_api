using BookStore.Application.Orders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStore.Infrastructure.BackgroundServices;

/// <summary>
/// Mỗi chu kỳ (mặc định 1 phút) gọi <see cref="IOrderExpirationService"/> trong một scope mới (DbContext là scoped).
/// Không để exception nào thoát ra làm sập app, trừ việc tắt app; job idempotent nên chạy lại sau restart không sai dữ liệu.
/// </summary>
public class ExpireOrdersWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<OrderOptions> options,
    ILogger<ExpireOrdersWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.ExpiryJobIntervalSeconds));

        try
        {
            // Chạy một lượt ngay khi khởi động để dọn đơn đã quá hạn trong lúc app tắt.
            do
            {
                await RunOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // App đang tắt.
        }
    }

    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IOrderExpirationService>();
            var expired = await service.ExpireDueOrdersAsync(stoppingToken);
            if (expired > 0)
                logger.LogInformation("Đã hết hạn {Count} đơn VNPay chưa thanh toán", expired);
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && stoppingToken.IsCancellationRequested))
        {
            logger.LogError(ex, "Job hết hạn đơn gặp lỗi, sẽ thử lại ở lượt sau");
        }
    }
}
