using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStore.Infrastructure.Persistence.Seed;

/// <summary>
/// Chạy <see cref="DemoSeeder"/> khi khởi động nếu được bật và đang ở môi trường cho phép (Development, Staging, Demo).
/// </summary>
public class DemoSeedHostedService(
    IServiceScopeFactory scopeFactory,
    IHostEnvironment environment,
    IOptions<DemoSeedOptions> options,
    ILogger<DemoSeedHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled)
            return;

        if (!IsAllowedEnvironment(environment))
        {
            logger.LogWarning("Bỏ qua DemoSeed vì môi trường {Environment} không được phép seed dữ liệu demo.", environment.EnvironmentName);
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DemoSeeder>().SeedAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static bool IsAllowedEnvironment(IHostEnvironment env) =>
        env.IsDevelopment() || env.IsStaging() || env.IsEnvironment("Demo");
}
