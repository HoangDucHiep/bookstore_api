using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Auth;
using BookStore.Application.Carts;
using BookStore.Application.Catalog.Books;
using BookStore.Application.Common.Models;
using BookStore.Application.Coupons;
using BookStore.Infrastructure.Persistence;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BookStore.IntegrationTests.Seed;

[Collection(PostgresCollection.Name)]
public class DemoSeedHostTests(PostgresFixture postgres) : IAsyncLifetime
{
    private AppDbContext _db = null!;

    public async Task InitializeAsync() => _db = await TestDatabase.CreateAsync(postgres.ConnectionString);

    public async Task DisposeAsync()
    {
        await _db.Database.EnsureDeletedAsync();
        await _db.DisposeAsync();
    }

    [Fact]
    public async Task Startup_InDevelopmentWithDemoSeedEnabled_SeedsIdempotentlyAndAllowsLoginAndCoupon()
    {
        var conn = _db.Database.GetConnectionString()!;
        await using (var first = CreateFactory(conn, "Development", autoMigrate: false, demoEnabled: true))
        {
            using var client = first.CreateClient();

            var books = await client.GetFromJsonAsync<PagedResult<BookListItemResponse>>("/api/v1/books?pageSize=50");
            books!.TotalCount.Should().BeGreaterThanOrEqualTo(30);

            var customerLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("customer@bookstore.local", "Customer1234"));
            customerLogin.StatusCode.Should().Be(HttpStatusCode.OK);
            var customerAuth = (await customerLogin.Content.ReadFromJsonAsync<AuthResponse>())!;

            var adminLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("admin@bookstore.local", "Admin1234"));
            adminLogin.StatusCode.Should().Be(HttpStatusCode.OK);

            var firstBookId = books.Items[0].Id;
            using var addCartReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/cart/items")
            {
                Content = JsonContent.Create(new AddCartItemRequest(firstBookId, 2)),
            };
            addCartReq.Headers.Authorization = new("Bearer", customerAuth.AccessToken);
            (await client.SendAsync(addCartReq)).StatusCode.Should().Be(HttpStatusCode.OK);

            using var couponReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/coupons/validate")
            {
                Content = JsonContent.Create(new ValidateCouponRequest("WELCOME10")),
            };
            couponReq.Headers.Authorization = new("Bearer", customerAuth.AccessToken);
            var couponRes = await client.SendAsync(couponReq);
            couponRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var validation = (await couponRes.Content.ReadFromJsonAsync<CouponPreviewResponse>())!;
            validation.IsValid.Should().BeTrue();
        }

        var booksAfterFirst = await _db.Books.CountAsync();
        var usersAfterFirst = await _db.Users.CountAsync();
        var couponsAfterFirst = await _db.Coupons.CountAsync();

        await using (var second = CreateFactory(conn, "Development", autoMigrate: false, demoEnabled: true))
        {
            using var client = second.CreateClient();
            (await client.GetAsync("/api/v1/health")).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        (await _db.Books.CountAsync()).Should().Be(booksAfterFirst);
        (await _db.Users.CountAsync()).Should().Be(usersAfterFirst);
        (await _db.Coupons.CountAsync()).Should().Be(couponsAfterFirst);
    }

    [Fact]
    public async Task Startup_InProductionEvenWithDemoSeedEnabled_DoesNotSeedDemoData()
    {
        var conn = _db.Database.GetConnectionString()!;
        await using var factory = CreateFactory(conn, "Production", autoMigrate: false, demoEnabled: true);
        using var client = factory.CreateClient();

        (await client.GetAsync("/api/v1/health")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await _db.Books.CountAsync()).Should().Be(0);
        (await _db.Categories.CountAsync()).Should().Be(0);
        (await _db.Coupons.CountAsync()).Should().Be(0);
        (await _db.Users.AnyAsync(u => u.Email == "customer@bookstore.local")).Should().BeFalse();
    }

    [Fact]
    public async Task Startup_WithAutoMigrateOnFreshDatabase_AppliesMigrationsAndSeeds()
    {
        var freshDbName = $"fresh_{Guid.NewGuid():N}";
        await using (var adminConn = new NpgsqlConnection(postgres.ConnectionString))
        {
            await adminConn.OpenAsync();
            await using var cmd = adminConn.CreateCommand();
            cmd.CommandText = $"CREATE DATABASE \"{freshDbName}\"";
            await cmd.ExecuteNonQueryAsync();
        }

        var freshConn = new NpgsqlConnectionStringBuilder(postgres.ConnectionString)
        {
            Database = freshDbName,
            Pooling = false,
        }.ConnectionString;

        try
        {
            await using var factory = CreateFactory(freshConn, "Development", autoMigrate: true, demoEnabled: true);
            using var client = factory.CreateClient();

            var response = await client.GetAsync("/api/v1/books?pageSize=50");
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var books = (await response.Content.ReadFromJsonAsync<PagedResult<BookListItemResponse>>())!;
            books.TotalCount.Should().BeGreaterThanOrEqualTo(30);
        }
        finally
        {
            await using var cleanup = new AppDbContext(
                new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(freshConn).Options);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    private static WebApplicationFactory<Program> CreateFactory(string connectionString, string environment, bool autoMigrate, bool demoEnabled) =>
        new BookStoreApiFactory(connectionString, environment).WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Database:AutoMigrate", autoMigrate.ToString());
            builder.UseSetting("DemoSeed:Enabled", demoEnabled.ToString());
            builder.UseSetting("DemoSeed:CustomerEmail", "customer@bookstore.local");
            builder.UseSetting("DemoSeed:CustomerPassword", "Customer1234");
            builder.UseSetting("Admin:Email", "admin@bookstore.local");
            builder.UseSetting("Admin:Password", "Admin1234");
        });
}
