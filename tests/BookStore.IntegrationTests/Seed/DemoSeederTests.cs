using BookStore.Domain.Users;
using BookStore.Infrastructure.Auth;
using BookStore.Infrastructure.Persistence;
using BookStore.Infrastructure.Persistence.Seed;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace BookStore.IntegrationTests.Seed;

[Collection(PostgresCollection.Name)]
public class DemoSeederTests(PostgresFixture postgres) : IAsyncLifetime
{
    private AppDbContext _db = null!;

    public async Task InitializeAsync() => _db = await TestDatabase.CreateAsync(postgres.ConnectionString);

    public async Task DisposeAsync()
    {
        await _db.Database.EnsureDeletedAsync();
        await _db.DisposeAsync();
    }

    private DemoSeeder Seeder(
        string? customerEmail = "customer@bookstore.local",
        string? customerPassword = "Customer1234",
        DateTime? now = null) => new(
        _db,
        new IdentityPasswordHasher(),
        new FakeClock(now ?? new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc)),
        Options.Create(new DemoSeedOptions
        {
            Enabled = true,
            CustomerEmail = customerEmail,
            CustomerPassword = customerPassword,
            CustomerFullName = "Demo Customer",
        }),
        NullLogger<DemoSeeder>.Instance);

    [Fact]
    public async Task Seed_EmptyDatabase_CreatesCatalog30PlusBooksCouponsAndDemoCustomer()
    {
        await Seeder().SeedAsync(default);

        var categories = await _db.Categories.AsNoTracking().ToListAsync();
        categories.Should().Contain(c => c.ParentId == null);
        categories.Should().Contain(c => c.ParentId != null);

        (await _db.Authors.CountAsync()).Should().BeGreaterThanOrEqualTo(5);
        (await _db.Publishers.CountAsync()).Should().BeGreaterThanOrEqualTo(3);

        var books = await _db.Books.AsNoTracking().Include(b => b.BookAuthors).ToListAsync();
        books.Count.Should().BeGreaterThanOrEqualTo(30);
        books.Should().OnlyContain(b => b.BookAuthors.Count >= 1);

        var coupons = await _db.Coupons.AsNoTracking().ToListAsync();
        coupons.Count.Should().BeGreaterThanOrEqualTo(2);
        coupons.Should().OnlyContain(c => c.IsActive);

        var customer = await _db.Users.AsNoTracking().SingleAsync();
        customer.Email.Should().Be("customer@bookstore.local");
        customer.Role.Should().Be(UserRole.Customer);
        customer.EmailConfirmed.Should().BeTrue();
        customer.IsActive.Should().BeTrue();
        customer.PasswordHash.Should().NotContain("Customer1234");
    }

    [Fact]
    public async Task Seed_EmptyDatabase_Creates100PlusBooksMostWithCoverImages()
    {
        await Seeder().SeedAsync(default);

        var books = await _db.Books.AsNoTracking().ToListAsync();
        books.Count.Should().BeGreaterThanOrEqualTo(100);
        books.Select(b => b.Slug).Should().OnlyHaveUniqueItems();
        books.Select(b => b.Isbn).Should().OnlyHaveUniqueItems();

        var images = await _db.BookImages.AsNoTracking().ToListAsync();
        images.Select(i => i.BookId).Should().OnlyHaveUniqueItems("mỗi sách demo chỉ có một ảnh bìa");
        images.Should().OnlyContain(i => i.IsPrimary && i.Url.StartsWith("https://covers.openlibrary.org/"));
        images.Count.Should().BeGreaterThanOrEqualTo(90);
    }

    [Fact]
    public async Task Seed_BookWithUploadedImage_KeepsItAndAddsNoCover()
    {
        await Seeder().SeedAsync(default);
        var book = await _db.Books.AsNoTracking().SingleAsync(b => b.Slug == "clean-code");
        _db.BookImages.RemoveRange(await _db.BookImages.Where(i => i.BookId == book.Id).ToListAsync());
        _db.BookImages.Add(BookStore.Domain.Catalog.BookImage.Create(
            book.Id, "/uploads/custom.webp", "/uploads/custom-thumb.webp", 0, true, DateTime.UtcNow));
        await _db.SaveChangesAsync();

        await Seeder().SeedAsync(default);

        var images = await _db.BookImages.AsNoTracking().Where(i => i.BookId == book.Id).ToListAsync();
        images.Should().ContainSingle().Which.Url.Should().Be("/uploads/custom.webp");
    }
    [Fact]
    public async Task Seed_RunTwice_DoesNotDuplicateAnyData()
    {
        await Seeder().SeedAsync(default);
        var categoryCount = await _db.Categories.CountAsync();
        var authorCount = await _db.Authors.CountAsync();
        var publisherCount = await _db.Publishers.CountAsync();
        var bookCount = await _db.Books.CountAsync();
        var couponCount = await _db.Coupons.CountAsync();
        var userCount = await _db.Users.CountAsync();

        await Seeder().SeedAsync(default);

        (await _db.Categories.CountAsync()).Should().Be(categoryCount);
        (await _db.Authors.CountAsync()).Should().Be(authorCount);
        (await _db.Publishers.CountAsync()).Should().Be(publisherCount);
        (await _db.Books.CountAsync()).Should().Be(bookCount);
        (await _db.Coupons.CountAsync()).Should().Be(couponCount);
        (await _db.Users.CountAsync()).Should().Be(userCount);
    }

    [Fact]
    public async Task Seed_ExistingRecords_AreNeverOverwritten()
    {
        await Seeder().SeedAsync(default);

        var book = await _db.Books.Include(b => b.BookAuthors).FirstAsync(b => b.Slug == "clean-code");
        var authorIds = book.BookAuthors.Select(ba => ba.AuthorId).ToList();
        book.Update("Clean Code (Edited)", book.Slug, book.Isbn, "Custom desc", 500_000m, null, 99, 2020, 400,
            book.CategoryId, book.PublisherId, isDiscontinued: true, authorIds, DateTime.UtcNow);

        var coupon = await _db.Coupons.FirstAsync(c => c.Code == "WELCOME10");
        coupon.Update(coupon.Code, coupon.Type, 15m, coupon.MinOrderAmount, coupon.MaxDiscountAmount,
            coupon.UsageLimit, coupon.PerUserLimit, coupon.StartsAt, coupon.ExpiresAt, isActive: false, DateTime.UtcNow);

        var customer = await _db.Users.SingleAsync();
        var originalHash = customer.PasswordHash;
        customer.UpdateProfile("Renamed Customer", "0900000000");

        var deletedBook = await _db.Books.FirstAsync(b => b.Slug == "clean-architecture");
        deletedBook.Delete(DateTime.UtcNow);

        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        await Seeder(customerPassword: "DifferentPassword999").SeedAsync(default);

        var reloadedBook = await _db.Books.AsNoTracking().SingleAsync(b => b.Slug == "clean-code");
        reloadedBook.Title.Should().Be("Clean Code (Edited)");
        reloadedBook.Price.Should().Be(500_000m);
        reloadedBook.Stock.Should().Be(99);
        reloadedBook.IsDiscontinued.Should().BeTrue();

        var reloadedCoupon = await _db.Coupons.AsNoTracking().SingleAsync(c => c.Code == "WELCOME10");
        reloadedCoupon.Value.Should().Be(15m);
        reloadedCoupon.IsActive.Should().BeFalse();

        var reloadedCustomer = await _db.Users.AsNoTracking().SingleAsync();
        reloadedCustomer.FullName.Should().Be("Renamed Customer");
        reloadedCustomer.PasswordHash.Should().Be(originalHash);

        (await _db.Books.AnyAsync(b => b.Slug == "clean-architecture")).Should().BeFalse();
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("customer@bookstore.local", null)]
    [InlineData("", "Customer1234")]
    public async Task Seed_WithoutCustomerCredentials_SeedsCatalogOnly(string? email, string? password)
    {
        await Seeder(customerEmail: email, customerPassword: password).SeedAsync(default);

        (await _db.Books.CountAsync()).Should().BeGreaterThanOrEqualTo(30);
        (await _db.Users.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Seed_ShortCustomerPassword_Throws()
    {
        var act = () => Seeder(customerPassword: "short").SeedAsync(default);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}
