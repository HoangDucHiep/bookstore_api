using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStore.Infrastructure.Persistence;

/// <summary>
/// Áp dụng EF Core migrations khi khởi động nếu <c>Database:AutoMigrate</c> được bật (phục vụ Docker/demo).
/// Phải đăng ký trước các seeder để bảng đã tồn tại trước khi seed.
/// </summary>
public class DatabaseMigrationHostedService(
    IServiceScopeFactory scopeFactory,
    IOptions<DatabaseOptions> options,
    ILogger<DatabaseMigrationHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!options.Value.AutoMigrate)
            return;

        logger.LogInformation("Đang áp dụng EF Core migrations...");
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync(cancellationToken);
        logger.LogInformation("Đã áp dụng EF Core migrations.");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
