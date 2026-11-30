using BookStore.Infrastructure.Persistence;
using BookStore.Infrastructure.Persistence.Seed;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace BookStore.IntegrationTests.Seed;

[Collection(PostgresCollection.Name)]
public class AdministrativeUnitSeederTests(PostgresFixture postgres) : IAsyncLifetime
{
    private AppDbContext _db = null!;

    public async Task InitializeAsync() => _db = await TestDatabase.CreateAsync(postgres.ConnectionString, withAdministrativeUnits: false);

    public async Task DisposeAsync()
    {
        await _db.Database.EnsureDeletedAsync();
        await _db.DisposeAsync();
    }

    private AdministrativeUnitSeeder Seeder() => new(_db, NullLogger<AdministrativeUnitSeeder>.Instance);

    [Fact]
    public async Task SeedAsync_EmptyDatabase_Inserts34ProvincesAnd3321Wards()
    {
        await Seeder().SeedAsync(CancellationToken.None);

        (await _db.Provinces.CountAsync()).Should().Be(34);
        (await _db.Wards.CountAsync()).Should().Be(3321);
    }

    [Fact]
    public async Task SeedAsync_RunTwice_DoesNotChangeCounts()
    {
        await Seeder().SeedAsync(CancellationToken.None);
        await Seeder().SeedAsync(CancellationToken.None);

        (await _db.Provinces.CountAsync()).Should().Be(34);
        (await _db.Wards.CountAsync()).Should().Be(3321);
    }

    [Fact]
    public async Task SeedAsync_ChangedNameInDatabase_RestoresNameFromData()
    {
        await Seeder().SeedAsync(CancellationToken.None);
        await _db.Provinces.Where(p => p.Code == TestLocations.HanoiCode)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Name, "Tên cũ"));
        _db.ChangeTracker.Clear(); // ExecuteUpdate không qua tracker nên phải bỏ entity cũ đang theo dõi.

        await Seeder().SeedAsync(CancellationToken.None);

        (await _db.Provinces.AsNoTracking().SingleAsync(p => p.Code == TestLocations.HanoiCode))
            .Name.Should().Be(TestLocations.HanoiName);
    }
}
