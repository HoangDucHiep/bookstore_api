using System.Linq.Expressions;
using BookStore.Application.Catalog.Books.Images;
using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Wishlist;
using BookStore.Application.Common.Models;
using BookStore.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Catalog.Books;

/// <summary>
/// Deleted Book bị lọc bằng global query filter nên mọi truy vấn ở đây (cả admin lẫn public) coi sách đã xóa là không tồn tại.
/// </summary>
public class BookService(
    IAppDbContext db, IClock clock, ICatalogCache cache, IWishlistPriceDropNotifier priceDropNotifier) : IBookService
{
    public Task<PagedResult<BookListItemResponse>> ListAsync(CatalogListQuery query, CancellationToken cancellationToken)
    {
        var books = db.Books.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            books = books.Where(b => b.Title.ToLower().Contains(term) || b.Slug.Contains(term));
        }

        return ProjectListItems(books.OrderByDescending(b => b.CreatedAt).ThenBy(b => b.Id))
            .ToPagedResultAsync(query, cancellationToken);
    }

    public Task<PagedResult<BookListItemResponse>> SearchAsync(BookListQuery query, CancellationToken cancellationToken)
    {
        var books = db.Books.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            var isbnTerm = term.Replace("-", "").Replace(" ", "");
            books = books.Where(b =>
                b.Title.ToLower().Contains(term)
                || (isbnTerm.Length > 0 && b.Isbn != null && b.Isbn.ToLower().Contains(isbnTerm))
                || b.BookAuthors.Any(ba => db.Authors.Any(a => a.Id == ba.AuthorId && a.Name.ToLower().Contains(term))));
        }

        if (query.CategoryId is { } categoryId)
        {
            books = books.Where(b =>
                b.CategoryId == categoryId
                || db.Categories.Any(c => c.Id == b.CategoryId && c.ParentId == categoryId));
        }

        if (query.AuthorId is { } authorId)
            books = books.Where(b => b.BookAuthors.Any(ba => ba.AuthorId == authorId));

        if (query.PublisherId is { } publisherId)
            books = books.Where(b => b.PublisherId == publisherId);

        if (query.MinPrice is { } minPrice)
            books = books.Where(b => (b.DiscountPrice ?? b.Price) >= minPrice);

        if (query.MaxPrice is { } maxPrice)
            books = books.Where(b => (b.DiscountPrice ?? b.Price) <= maxPrice);

        if (query.InStock is { } inStock)
            books = inStock
                ? books.Where(b => b.Stock > 0 && !b.IsDiscontinued)
                : books.Where(b => b.Stock == 0 || b.IsDiscontinued);

        if (query.MinRating is { } minRating)
            books = books.Where(b => b.AverageRating >= minRating);

        var ordered = BookSortBy.Normalize(query.SortBy) switch
        {
            BookSortBy.PriceAsc => books.OrderBy(b => b.DiscountPrice ?? b.Price).ThenByDescending(b => b.CreatedAt).ThenBy(b => b.Id),
            BookSortBy.PriceDesc => books.OrderByDescending(b => b.DiscountPrice ?? b.Price).ThenByDescending(b => b.CreatedAt).ThenBy(b => b.Id),
            BookSortBy.Bestselling => books.OrderByDescending(b => b.SoldCount).ThenByDescending(b => b.CreatedAt).ThenBy(b => b.Id),
            BookSortBy.Rating => books.OrderByDescending(b => b.AverageRating).ThenByDescending(b => b.ReviewCount).ThenByDescending(b => b.CreatedAt).ThenBy(b => b.Id),
            _ => books.OrderByDescending(b => b.CreatedAt).ThenBy(b => b.Id),
        };

        return ProjectListItems(ordered).ToPagedResultAsync(query.Page, query.PageSize, cancellationToken);
    }

    public async Task<IReadOnlyList<BookListItemResponse>> GetRelatedAsync(
        Guid id, RelatedBooksQuery query, CancellationToken cancellationToken)
    {
        var categoryId = await db.Books.AsNoTracking()
            .Where(b => b.Id == id)
            .Select(b => (Guid?)b.CategoryId)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy sách.");

        var items = await ProjectListItems(
                db.Books.AsNoTracking()
                    .Where(b => b.CategoryId == categoryId && b.Id != id)
                    .OrderByDescending(b => b.SoldCount)
                    .ThenByDescending(b => b.AverageRating)
                    .ThenByDescending(b => b.CreatedAt)
                    .ThenBy(b => b.Id)
                    .Take(query.Limit))
            .ToListAsync(cancellationToken);

        return items;
    }

    public Task<PagedResult<BookListItemResponse>> GetBestSellersAsync(
        FeaturedBooksQuery query, CancellationToken cancellationToken) =>
        GetFeaturedAsync(
            "best-sellers", query,
            db.Books.AsNoTracking()
                .OrderByDescending(b => b.SoldCount)
                .ThenByDescending(b => b.CreatedAt)
                .ThenBy(b => b.Id),
            cancellationToken);

    public Task<PagedResult<BookListItemResponse>> GetNewestAsync(
        FeaturedBooksQuery query, CancellationToken cancellationToken) =>
        GetFeaturedAsync(
            "newest", query,
            db.Books.AsNoTracking()
                .OrderByDescending(b => b.CreatedAt)
                .ThenBy(b => b.Id),
            cancellationToken);

    // Page quá lớn không được cache (người gọi ẩn danh có thể tạo vô hạn key); vẫn trả dữ liệu mới từ DB.
    private Task<PagedResult<BookListItemResponse>> GetFeaturedAsync(
        string name, FeaturedBooksQuery query, IOrderedQueryable<Book> ordered, CancellationToken cancellationToken)
    {
        Task<PagedResult<BookListItemResponse>> Load(CancellationToken ct) =>
            ProjectListItems(ordered).ToPagedResultAsync(query.Page, query.PageSize, ct);

        if (!CatalogCachePolicy.IsCacheable(query.Page, query.PageSize))
            return Load(cancellationToken);

        return cache.GetOrCreateAsync(
            CatalogCacheRegion.Books,
            $"{name}:p{query.Page}:s{query.PageSize}",
            async ct => CatalogCachePolicy.Freeze(await Load(ct)),
            cancellationToken);
    }

    private IQueryable<BookListItemResponse> ProjectListItems(IQueryable<Book> books) =>
        books.Select(b => new BookListItemResponse(
            b.Id, b.Title, b.Slug, b.Isbn, b.Price, b.DiscountPrice, b.DiscountPrice ?? b.Price,
            b.Stock, b.IsDiscontinued, b.AverageRating, b.ReviewCount, b.SoldCount,
            db.Categories.Where(c => c.Id == b.CategoryId).Select(c => c.Name).First(),
            db.Publishers.Where(p => p.Id == b.PublisherId).Select(p => p.Name).First(),
            db.Authors.Where(a => b.BookAuthors.Any(ba => ba.AuthorId == a.Id))
                .OrderBy(a => a.Name).ThenBy(a => a.Id)
                .Select(a => new BookAuthorResponse(a.Id, a.Name)).ToList(),
            b.CreatedAt, b.UpdatedAt,
            // Ảnh chính trước, rồi theo SortOrder; sách chưa có ảnh thì null để frontend hiện khung trống.
            db.BookImages.Where(i => i.BookId == b.Id)
                .OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).Select(i => i.Url).FirstOrDefault(),
            db.BookImages.Where(i => i.BookId == b.Id)
                .OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).Select(i => i.ThumbnailUrl).FirstOrDefault()));

    public async Task<BookDetailResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await QueryDetails(b => b.Id == id, cancellationToken)
        ?? throw new NotFoundException("Không tìm thấy sách.");

    // Slug sinh từ tiêu đề không bao giờ có dạng Guid, nên hai cách tra không chồng lấn nhau.
    public Task<BookDetailResponse> GetByIdOrSlugAsync(string idOrSlug, CancellationToken cancellationToken) =>
        Guid.TryParse(idOrSlug, out var id) ? GetAsync(id, cancellationToken) : GetBySlugAsync(idOrSlug, cancellationToken);

    public async Task<BookDetailResponse> GetBySlugAsync(string slug, CancellationToken cancellationToken)
    {
        var normalized = slug.Trim().ToLowerInvariant();
        return await QueryDetails(b => b.Slug == normalized, cancellationToken)
               ?? throw new NotFoundException("Không tìm thấy sách.");
    }

    public async Task<BookDetailResponse> CreateAsync(BookRequest request, CancellationToken cancellationToken)
    {
        var (title, slug, isbn) = NormalizeInputs(request, currentSlug: null);
        await EnsureReferencesExistAsync(request, cancellationToken);
        await EnsureUniqueAsync(excludeId: null, slug, isbn, cancellationToken);

        var book = Book.Create(title, slug, isbn, request.Description, request.Price, request.DiscountPrice,
            request.Stock, request.PublishedYear, request.Pages, request.CategoryId, request.PublisherId,
            request.IsDiscontinued, request.AuthorIds, clock.UtcNow);
        db.Books.Add(book);
        await SaveWithConflictHandlingAsync(cancellationToken);
        cache.Invalidate(CatalogCacheRegion.Books);
        return await GetAsync(book.Id, cancellationToken);
    }

    public async Task<BookDetailResponse> UpdateAsync(Guid id, BookRequest request, CancellationToken cancellationToken)
    {
        var book = await db.Books.Include(b => b.BookAuthors).SingleOrDefaultAsync(b => b.Id == id, cancellationToken)
                   ?? throw new NotFoundException("Không tìm thấy sách.");

        var (title, slug, isbn) = NormalizeInputs(request, book.Slug);
        await EnsureReferencesExistAsync(request, cancellationToken);
        await EnsureUniqueAsync(id, slug, isbn, cancellationToken);

        var previousSellingPrice = book.SellingPrice;
        book.Update(title, slug, isbn, request.Description, request.Price, request.DiscountPrice,
            request.Stock, request.PublishedYear, request.Pages, request.CategoryId, request.PublisherId,
            request.IsDiscontinued, request.AuthorIds, clock.UtcNow);
        // Email giảm giá vào outbox trước SaveChanges để commit cùng giá mới (outbox pattern): giá đổi thì email chắc chắn có, và ngược lại.
        await priceDropNotifier.EnqueueIfPriceDroppedAsync(book, previousSellingPrice, cancellationToken);
        await SaveWithConflictHandlingAsync(cancellationToken);
        cache.Invalidate(CatalogCacheRegion.Books);
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var book = await db.Books.SingleOrDefaultAsync(b => b.Id == id, cancellationToken)
                   ?? throw new NotFoundException("Không tìm thấy sách.");

        book.Delete(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        cache.Invalidate(CatalogCacheRegion.Books);
    }

    private Task<BookDetailResponse?> QueryDetails(Expression<Func<Book, bool>> predicate, CancellationToken cancellationToken) =>
        db.Books.AsNoTracking()
            .Where(predicate)
            .Select(b => new BookDetailResponse(
                b.Id, b.Title, b.Slug, b.Isbn, b.Description, b.Price, b.DiscountPrice, b.DiscountPrice ?? b.Price,
                b.Stock, b.PublishedYear, b.Pages, b.IsDiscontinued, b.AverageRating, b.ReviewCount, b.SoldCount,
                db.Categories.Where(c => c.Id == b.CategoryId)
                    .Select(c => new BookCategoryResponse(c.Id, c.Name, c.Slug)).First(),
                db.Publishers.Where(p => p.Id == b.PublisherId)
                    .Select(p => new BookPublisherResponse(p.Id, p.Name)).First(),
                db.Authors.Where(a => b.BookAuthors.Any(ba => ba.AuthorId == a.Id))
                    .OrderBy(a => a.Name).ThenBy(a => a.Id)
                    .Select(a => new BookAuthorResponse(a.Id, a.Name)).ToList(),
                db.BookImages.Where(i => i.BookId == b.Id)
                    .OrderBy(i => i.SortOrder).ThenBy(i => i.CreatedAt).ThenBy(i => i.Id)
                    .Select(i => new BookImageResponse(i.Id, i.Url, i.ThumbnailUrl, i.IsPrimary, i.SortOrder)).ToList(),
                b.CreatedAt, b.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken);

    // currentSlug != null nghĩa là đang cập nhật: slug trống thì giữ slug cũ để không vỡ URL công khai khi đổi tiêu đề.
    private static (string Title, string Slug, string? Isbn) NormalizeInputs(BookRequest request, string? currentSlug)
    {
        var title = request.Title.Trim();
        var slug = !string.IsNullOrWhiteSpace(request.Slug)
            ? request.Slug.Trim().ToLowerInvariant()
            : currentSlug ?? SlugGenerator.FromName(title);
        // Bỏ gạch ngang/khoảng trắng để cùng một ISBN luôn có cùng một dạng lưu trữ.
        var isbn = string.IsNullOrWhiteSpace(request.Isbn)
            ? null
            : request.Isbn.Replace("-", "").Replace(" ", "").ToUpperInvariant();
        return (title, slug, isbn);
    }

    private async Task EnsureReferencesExistAsync(BookRequest request, CancellationToken cancellationToken)
    {
        if (!await db.Categories.AnyAsync(c => c.Id == request.CategoryId, cancellationToken))
            throw new NotFoundException("Không tìm thấy danh mục.");
        if (!await db.Publishers.AnyAsync(p => p.Id == request.PublisherId, cancellationToken))
            throw new NotFoundException("Không tìm thấy nhà xuất bản.");

        var authorIds = request.AuthorIds.Distinct().ToList();
        var found = await db.Authors.CountAsync(a => authorIds.Contains(a.Id), cancellationToken);
        if (found != authorIds.Count)
            throw new NotFoundException("Không tìm thấy một hoặc nhiều tác giả.");
    }

    private async Task EnsureUniqueAsync(Guid? excludeId, string slug, string? isbn, CancellationToken cancellationToken)
    {
        // Slug giữ chỗ cả với sách đã xóa (IgnoreQueryFilters) vì unique index trong DB áp dụng cho mọi dòng.
        if (await db.Books.IgnoreQueryFilters().AnyAsync(b => b.Id != excludeId && b.Slug == slug, cancellationToken))
            throw new ConflictException("Slug sách đã tồn tại.");

        if (isbn is not null && await db.Books.AnyAsync(b => b.Id != excludeId && b.Isbn == isbn, cancellationToken))
            throw new ConflictException("ISBN đã tồn tại.");
    }

    private async Task SaveWithConflictHandlingAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Sách vừa bị ghi bởi yêu cầu khác (checkout trừ kho, hủy đơn trả kho, hoặc điểm đánh giá vừa đổi); ghi đè bản cũ sẽ làm mất thay đổi đó.
            throw new ConflictException("Sách vừa được thay đổi (tồn kho, điểm đánh giá hoặc do một yêu cầu khác). Vui lòng tải lại sách rồi thử lại.");
        }
        catch (DbUpdateException ex) when (CatalogDbErrors.IsUniqueViolation(ex))
        {
            throw new ConflictException("Slug hoặc ISBN của sách đã tồn tại.");
        }
        catch (DbUpdateException ex) when (CatalogDbErrors.IsForeignKeyViolation(ex))
        {
            // Tác giả/NXB/danh mục bị xóa giữa lúc kiểm tra và lúc lưu.
            throw new ConflictException("Tác giả, nhà xuất bản hoặc danh mục vừa bị thay đổi, vui lòng thử lại.");
        }
    }
}
