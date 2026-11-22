using BookStore.Application.Maintenance;
using BookStore.Infrastructure.BackgroundServices;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace BookStore.IntegrationTests.Maintenance;

public class DataCleanupWorkerTests
{
    private class ThrowingService : IDataCleanupService
    {
        public int Calls;

        public Task<DataCleanupResult> CleanAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            throw new InvalidOperationException("db unreachable");
        }
    }

    [Fact]
    public async Task Worker_ServiceThrows_KeepsRunningAndStopsCleanly()
    {
        var service = new ThrowingService();
        var services = new ServiceCollection().AddSingleton<IDataCleanupService>(service).BuildServiceProvider();
        var worker = new DataCleanupWorker(
            services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new DataCleanupOptions { IntervalMinutes = 0.001 }), // khoảng 60ms
            NullLogger<DataCleanupWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (Volatile.Read(ref service.Calls) < 3 && DateTime.UtcNow < deadline)
            await Task.Delay(20);
        await worker.StopAsync(CancellationToken.None);

        service.Calls.Should().BeGreaterThan(2, "một lượt lỗi không được làm job dừng (gồm cả lượt chạy ngay khi khởi động)");
        worker.ExecuteTask!.IsFaulted.Should().BeFalse();
    }
}
