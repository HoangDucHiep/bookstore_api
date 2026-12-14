using BookStore.Application.Auth;
using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Catalog;
using BookStore.Domain.Coupons;
using BookStore.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStore.Infrastructure.Persistence.Seed;

/// <summary>
/// Tạo dữ liệu demo (danh mục, tác giả, nhà xuất bản, 100+ sách kèm ảnh bìa, coupon và 1 tài khoản khách hàng demo).
/// Idempotent và không bao giờ ghi đè dữ liệu đã tồn tại.
/// </summary>
public class DemoSeeder(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    IClock clock,
    IOptions<DemoSeedOptions> options,
    ILogger<DemoSeeder> logger)
{
    private const int MinPasswordLength = 8;

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;

        var categoryIds = await EnsureCategoriesAsync(now, cancellationToken);
        var authorIds = await EnsureAuthorsAsync(now, cancellationToken);
        var publisherIds = await EnsurePublishersAsync(now, cancellationToken);
        await EnsureBooksAsync(categoryIds, authorIds, publisherIds, now, cancellationToken);
        await EnsureBookCoversAsync(now, cancellationToken);
        await EnsureCouponsAsync(now, cancellationToken);
        await EnsureCustomerAsync(now, cancellationToken);
    }

    private async Task<Dictionary<string, Guid>> EnsureCategoriesAsync(DateTime now, CancellationToken cancellationToken)
    {
        var existing = await db.Categories.AsNoTracking()
            .Select(c => new { c.Id, c.Slug, c.Name })
            .ToListAsync(cancellationToken);

        var bySlug = existing.ToDictionary(c => c.Slug, c => c.Id, StringComparer.OrdinalIgnoreCase);
        var existingNames = existing.Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var parents = DemoCatalogData.AllCategories.Where(c => c.ParentSlug is null).ToList();
        var addedParents = 0;
        foreach (var seed in parents)
        {
            if (bySlug.ContainsKey(seed.Slug) || existingNames.Contains(seed.Name))
                continue;

            var category = Category.Create(seed.Name, seed.Slug, null, now);
            db.Categories.Add(category);
            bySlug[category.Slug] = category.Id;
            existingNames.Add(category.Name);
            addedParents++;
        }

        if (addedParents > 0)
            await db.SaveChangesAsync(cancellationToken);

        var children = DemoCatalogData.AllCategories.Where(c => c.ParentSlug is not null).ToList();
        var addedChildren = 0;
        foreach (var seed in children)
        {
            if (bySlug.ContainsKey(seed.Slug) || existingNames.Contains(seed.Name))
                continue;

            if (!bySlug.TryGetValue(seed.ParentSlug!, out var parentId))
                continue;

            var category = Category.Create(seed.Name, seed.Slug, parentId, now);
            db.Categories.Add(category);
            bySlug[category.Slug] = category.Id;
            existingNames.Add(category.Name);
            addedChildren++;
        }

        if (addedChildren > 0)
            await db.SaveChangesAsync(cancellationToken);

        return bySlug;
    }

    private async Task<Dictionary<string, Guid>> EnsureAuthorsAsync(DateTime now, CancellationToken cancellationToken)
    {
        var byName = await db.Authors.AsNoTracking()
            .ToDictionaryAsync(a => a.Name, a => a.Id, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var added = 0;
        foreach (var seed in DemoCatalogData.AllAuthors)
        {
            if (byName.ContainsKey(seed.Name))
                continue;

            var author = Author.Create(seed.Name, seed.Bio, now);
            db.Authors.Add(author);
            byName[author.Name] = author.Id;
            added++;
        }

        if (added > 0)
            await db.SaveChangesAsync(cancellationToken);

        return byName;
    }

    private async Task<Dictionary<string, Guid>> EnsurePublishersAsync(DateTime now, CancellationToken cancellationToken)
    {
        var byName = await db.Publishers.AsNoTracking()
            .ToDictionaryAsync(p => p.Name, p => p.Id, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var added = 0;
        foreach (var name in DemoCatalogData.AllPublishers)
        {
            if (byName.ContainsKey(name))
                continue;

            var publisher = Publisher.Create(name, now);
            db.Publishers.Add(publisher);
            byName[publisher.Name] = publisher.Id;
            added++;
        }

        if (added > 0)
            await db.SaveChangesAsync(cancellationToken);

        return byName;
    }

    private async Task EnsureBooksAsync(
        IReadOnlyDictionary<string, Guid> categoryIds,
        IReadOnlyDictionary<string, Guid> authorIds,
        IReadOnlyDictionary<string, Guid> publisherIds,
        DateTime now,
        CancellationToken cancellationToken)
    {
        // Đọc cả sách đã xóa mềm để không trùng unique index Slug hay tạo lại sách admin đã xóa.
        var existing = await db.Books.IgnoreQueryFilters().AsNoTracking()
            .Select(b => new { b.Slug, b.Isbn, b.IsDeleted })
            .ToListAsync(cancellationToken);

        var existingSlugs = existing.Select(b => b.Slug).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingIsbns = existing
            .Where(b => !b.IsDeleted && b.Isbn is not null)
            .Select(b => b.Isbn!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var added = 0;
        foreach (var seed in DemoCatalogData.AllBooks)
        {
            if (existingSlugs.Contains(seed.Slug) || existingIsbns.Contains(seed.Isbn))
                continue;

            if (!categoryIds.TryGetValue(seed.CategorySlug, out var categoryId)
                || !publisherIds.TryGetValue(seed.PublisherName, out var publisherId))
                continue;

            var resolvedAuthors = seed.AuthorNames
                .Where(authorIds.ContainsKey)
                .Select(n => authorIds[n])
                .ToList();
            if (resolvedAuthors.Count == 0)
                continue;

            var book = Book.Create(
                seed.Title,
                seed.Slug,
                seed.Isbn,
                seed.Description,
                seed.Price,
                seed.DiscountPrice,
                seed.Stock,
                seed.PublishedYear,
                seed.Pages,
                categoryId,
                publisherId,
                isDiscontinued: false,
                resolvedAuthors,
                now);

            db.Books.Add(book);
            existingSlugs.Add(book.Slug);
            existingIsbns.Add(seed.Isbn);
            added++;
        }

        if (added > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Đã seed {BookCount} sách demo.", added);
        }
    }

    /// <summary>
    /// Gắn ảnh bìa cho sách demo chưa có ảnh nào. Ảnh dẫn tới Open Library nên không đi qua IFileStorage;
    /// sách đã có ảnh (do admin upload) thì giữ nguyên.
    /// </summary>
    private async Task EnsureBookCoversAsync(DateTime now, CancellationToken cancellationToken)
    {
        var slugs = DemoCatalogData.CoverIds.Keys.ToList();
        var books = await db.Books.AsNoTracking()
            .Where(b => slugs.Contains(b.Slug))
            .Select(b => new { b.Id, b.Slug, HasImage = db.BookImages.Any(i => i.BookId == b.Id) })
            .ToListAsync(cancellationToken);

        var added = 0;
        foreach (var book in books.Where(b => !b.HasImage))
        {
            var coverId = DemoCatalogData.CoverIds[book.Slug];
            db.BookImages.Add(BookImage.Create(
                book.Id,
                $"https://covers.openlibrary.org/b/id/{coverId}-L.jpg",
                $"https://covers.openlibrary.org/b/id/{coverId}-M.jpg",
                sortOrder: 0,
                isPrimary: true,
                now));
            added++;
        }

        if (added > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Đã seed {ImageCount} ảnh bìa sách demo.", added);
        }
    }
    private async Task EnsureCouponsAsync(DateTime now, CancellationToken cancellationToken)
    {
        // Đọc cả coupon đã xóa mềm để không tạo lại mã admin đã chủ động xóa.
        var existingCodes = (await db.Coupons.IgnoreQueryFilters().AsNoTracking()
                .Select(c => c.Code)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var added = 0;
        foreach (var seed in DemoCatalogData.AllCoupons)
        {
            var code = CouponCode.Normalize(seed.Code);
            if (existingCodes.Contains(code))
                continue;

            var coupon = Coupon.Create(
                code,
                seed.Type,
                seed.Value,
                seed.MinOrderAmount,
                seed.MaxDiscountAmount,
                seed.UsageLimit,
                seed.PerUserLimit,
                now.AddDays(-1),
                now.AddYears(2),
                isActive: true,
                now);

            db.Coupons.Add(coupon);
            existingCodes.Add(code);
            added++;
        }

        if (added > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Đã seed {CouponCount} coupon demo.", added);
        }
    }

    private async Task EnsureCustomerAsync(DateTime now, CancellationToken cancellationToken)
    {
        var config = options.Value;
        if (string.IsNullOrWhiteSpace(config.CustomerEmail) || string.IsNullOrEmpty(config.CustomerPassword))
        {
            logger.LogInformation("Không cấu hình DemoSeed__CustomerEmail/DemoSeed__CustomerPassword, bỏ qua seed khách hàng demo.");
            return;
        }

        if (config.CustomerPassword.Length < MinPasswordLength)
            throw new InvalidOperationException($"DemoSeed__CustomerPassword phải có ít nhất {MinPasswordLength} ký tự.");

        var email = EmailNormalizer.Normalize(config.CustomerEmail);
        if (await db.Users.AnyAsync(u => u.Email == email, cancellationToken))
            return;

        var fullName = string.IsNullOrWhiteSpace(config.CustomerFullName)
            ? "Demo Customer"
            : config.CustomerFullName.Trim();

        var customer = User.Register(email, passwordHasher.Hash(config.CustomerPassword), fullName, now);
        customer.ConfirmEmail();
        db.Users.Add(customer);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Đã seed tài khoản khách hàng demo.");
        }
        catch (DbUpdateException)
        {
            // Hai instance khởi động cùng lúc: unique index chặn bản ghi thứ hai, kết quả vẫn đúng.
            if (!await db.Users.AsNoTracking().AnyAsync(u => u.Email == email, cancellationToken))
                throw;
            logger.LogInformation("Tài khoản khách hàng demo vừa được instance khác seed.");
        }
    }
}
