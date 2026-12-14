using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BookStore.Infrastructure.Persistence.Seed;

/// <summary>Nạp dữ liệu tham chiếu hành chính ở MỌI môi trường (đây không phải dữ liệu demo); lỗi thì dừng app.</summary>
public class AdministrativeUnitSeedHostedService(IServiceScopeFactory scopeFactory) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AdministrativeUnitSeeder>().SeedAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
