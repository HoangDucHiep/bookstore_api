using BookStore.Application.Orders;
using BookStore.Infrastructure.BackgroundServices;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace BookStore.IntegrationTests.BackgroundServices;

public class ExpireOrdersWorkerTests
{
    private class ThrowingService : IOrderExpirationService
    {
        public int Calls;

        public Task<int> ExpireDueOrdersAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            throw new InvalidOperationException("db unreachable");
        }
    }

    [Fact]
    public async Task Worker_ServiceThrows_KeepsRunningAndStopsCleanly()
    {
        var service = new ThrowingService();
        var services = new ServiceCollection().AddSingleton<IOrderExpirationService>(service).BuildServiceProvider();
        var worker = new ExpireOrdersWorker(
            services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new OrderOptions { ExpiryJobIntervalSeconds = 0.05 }),
            NullLogger<ExpireOrdersWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        // Đợi theo điều kiện (tối đa 10s) thay vì ngủ cố định, để không flaky trên máy CI chậm.
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (Volatile.Read(ref service.Calls) < 3 && DateTime.UtcNow < deadline)
            await Task.Delay(20);
        await worker.StopAsync(CancellationToken.None);

        service.Calls.Should().BeGreaterThan(2, "một lượt lỗi không được làm job dừng (gồm cả lượt chạy ngay khi khởi động)");
        worker.ExecuteTask!.IsFaulted.Should().BeFalse();
    }
}
