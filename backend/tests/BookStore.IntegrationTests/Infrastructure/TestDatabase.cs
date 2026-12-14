using BookStore.Infrastructure.Persistence;
using BookStore.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace BookStore.IntegrationTests.Infrastructure;

public static class TestDatabase
{
    private const string TemplateName = "test_template_seeded";

    /// <summary>
    /// Tạo database template (đã migrate + seed đơn vị hành chính) một lần cho cả container; mỗi test sau đó
    /// chỉ cần CREATE DATABASE ... TEMPLATE nên không phải seed lại ~3.3k dòng cho từng test.
    /// </summary>
    public static async Task CreateTemplateAsync(string containerConnectionString)
    {
        await using (var db = await CreateAsync(containerConnectionString, TemplateName, seeded: false))
            await new AdministrativeUnitSeeder(db, NullLogger<AdministrativeUnitSeeder>.Instance).SeedAsync(CancellationToken.None);

        // CREATE DATABASE ... TEMPLATE yêu cầu không còn kết nối nào tới template.
        NpgsqlConnection.ClearAllPools();
    }

    /// <summary>Tạo một database mới trong container dùng chung: bản sao template (đã seed) hoặc database trống đã áp migration.</summary>
    public static Task<AppDbContext> CreateAsync(string containerConnectionString, bool withAdministrativeUnits = true) =>
        CreateAsync(containerConnectionString, $"test_{Guid.NewGuid():N}", seeded: withAdministrativeUnits);

    private static async Task<AppDbContext> CreateAsync(string containerConnectionString, string name, bool seeded)
    {
        if (seeded)
        {
            await using var admin = new NpgsqlConnection(containerConnectionString);
            await admin.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{name}\" TEMPLATE \"{TemplateName}\"", admin);
            await command.ExecuteNonQueryAsync();
        }

        var builder = new NpgsqlConnectionStringBuilder(containerConnectionString)
        {
            Database = name,
            Pooling = false,
        };
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(builder.ConnectionString).Options);
        if (!seeded)
            await db.Database.MigrateAsync();
        return db;
    }
}
