using BookStore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BookStore.IntegrationTests.Infrastructure;

public static class TestDatabase
{
    /// <summary>Tạo một database mới (áp migration) trong container dùng chung.</summary>
    public static async Task<AppDbContext> CreateAsync(string containerConnectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(containerConnectionString)
        {
            Database = $"test_{Guid.NewGuid():N}",
            Pooling = false,
        };
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(builder.ConnectionString).Options);
        await db.Database.MigrateAsync();
        return db;
    }
}
