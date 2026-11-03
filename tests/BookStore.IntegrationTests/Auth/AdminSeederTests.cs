using BookStore.Infrastructure.Auth;
using BookStore.Infrastructure.Persistence;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace BookStore.IntegrationTests.Auth;

[Collection(PostgresCollection.Name)]
public class AdminSeederTests(PostgresFixture postgres) : IAsyncLifetime
{
    private AppDbContext _db = null!;

    public async Task InitializeAsync() => _db = await TestDatabase.CreateAsync(postgres.ConnectionString);

    public async Task DisposeAsync()
    {
        await _db.Database.EnsureDeletedAsync();
        await _db.DisposeAsync();
    }

    private AdminSeeder Seeder(string? email, string? password) => new(
        _db, new IdentityPasswordHasher(), new FakeClock(DateTime.UtcNow),
        Options.Create(new AdminOptions { Email = email, Password = password }),
        NullLogger<AdminSeeder>.Instance);

    [Fact]
    public async Task Seed_RunTwice_CreatesOneAdmin()
    {
        await Seeder("admin@example.com", "AdminPass123").SeedAsync(default);
        await Seeder("admin@example.com", "AdminPass123").SeedAsync(default);

        (await _db.Users.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Seed_ExistingAdmin_PasswordIsNotOverwritten()
    {
        await Seeder("admin@example.com", "AdminPass123").SeedAsync(default);
        var before = await _db.Users.AsNoTracking().Select(u => u.PasswordHash).SingleAsync();

        await Seeder("admin@example.com", "OtherPass456").SeedAsync(default);

        (await _db.Users.AsNoTracking().Select(u => u.PasswordHash).SingleAsync()).Should().Be(before);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("admin@example.com", null)]
    [InlineData("", "AdminPass123")]
    public async Task Seed_NotConfigured_DoesNothing(string? email, string? password)
    {
        await Seeder(email, password).SeedAsync(default);

        (await _db.Users.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Seed_ShortPassword_Throws()
    {
        var act = () => Seeder("admin@example.com", "short").SeedAsync(default);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}
