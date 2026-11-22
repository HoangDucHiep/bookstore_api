using BookStore.Application.Maintenance;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStore.Infrastructure.BackgroundServices;

/// <summary>
/// Mỗi chu kỳ (mặc định 60 phút) gọi <see cref="IDataCleanupService"/> trong một scope mới (DbContext là scoped).
/// Không để exception nào thoát ra làm sập app; job idempotent nên chạy lại sau restart không sai dữ liệu.
/// </summary>
public class DataCleanupWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<DataCleanupOptions> options,
    ILogger<DataCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.Value.IntervalMinutes));

        try
        {
            // Chạy một lượt ngay khi khởi động để dọn phần tồn đọng trong lúc app tắt.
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
            var service = scope.ServiceProvider.GetRequiredService<IDataCleanupService>();
            var result = await service.CleanAsync(stoppingToken);
            if (result.Total > 0)
                logger.LogInformation(
                    "Đã dọn dữ liệu cũ: {RefreshTokens} refresh token, {EmailTokens} email token, {SentEmails} email đã gửi, " +
                    "{FailedEmails} email lỗi, {Books} sách, {Coupons} coupon, {StalePayments} giao dịch thanh toán treo",
                    result.RefreshTokens, result.EmailTokens, result.SentEmails, result.FailedEmails,
                    result.Books, result.Coupons, result.StalePayments);
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && stoppingToken.IsCancellationRequested))
        {
            logger.LogError(ex, "Job dọn dữ liệu gặp lỗi, sẽ thử lại ở lượt sau");
        }
    }
}
