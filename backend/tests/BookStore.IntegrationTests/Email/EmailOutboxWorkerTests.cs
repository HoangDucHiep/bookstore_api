using BookStore.Infrastructure.Email;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace BookStore.IntegrationTests.Email;

public class EmailOutboxWorkerTests
{
    private class ThrowingProcessor : IEmailOutboxProcessor
    {
        public int Calls;

        public Task ProcessPendingAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            throw new InvalidOperationException("db unreachable");
        }
    }

    [Fact]
    public async Task Worker_ProcessorThrows_KeepsRunningAndStopsCleanly()
    {
        var processor = new ThrowingProcessor();
        var services = new ServiceCollection().AddSingleton<IEmailOutboxProcessor>(processor).BuildServiceProvider();
        var worker = new EmailOutboxWorker(
            services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new EmailOptions { PollIntervalSeconds = 0.05 }),
            NullLogger<EmailOutboxWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        // Đợi theo điều kiện (tối đa 10s) thay vì ngủ cố định, để không flaky trên máy CI chậm.
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (Volatile.Read(ref processor.Calls) < 2 && DateTime.UtcNow < deadline)
            await Task.Delay(20);
        await worker.StopAsync(CancellationToken.None);

        processor.Calls.Should().BeGreaterThan(1, "một lượt lỗi không được làm job dừng");
        worker.ExecuteTask!.IsFaulted.Should().BeFalse();
    }
}
