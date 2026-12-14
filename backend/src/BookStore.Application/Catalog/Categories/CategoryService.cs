using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Common.Models;
using BookStore.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Catalog.Categories;

public class CategoryService(IAppDbContext db, IClock clock, ICatalogCache cache) : ICategoryService
{
    public Task<PagedResult<CategoryResponse>> ListAsync(CatalogListQuery query, CancellationToken cancellationToken)
    {
        var term = query.Search?.Trim().ToLowerInvariant() ?? "";

        // Chỉ cache danh sách thuần, không tìm kiếm tự do và Page/PageSize trong giới hạn; còn lại đọc thẳng DB.
        if (term.Length > 0 || !CatalogCachePolicy.IsCacheable(query.Page, query.PageSize))
            return LoadListAsync(query, term, cancellationToken);

        return cache.GetOrCreateAsync(
            CatalogCacheRegion.Categories,
            $"list:p{query.Page}:s{query.PageSize}",
            async ct => CatalogCachePolicy.Freeze(await LoadListAsync(query, term, ct)),
            cancellationToken);
    }

    private async Task<PagedResult<CategoryResponse>> LoadListAsync(
        CatalogListQuery query, string term, CancellationToken cancellationToken)
    {
        var categories = db.Categories.AsNoTracking();
        if (term.Length > 0)
            categories = categories.Where(c => c.Name.ToLower().Contains(term) || c.Slug.Contains(term));

        return await categories
            .OrderBy(c => c.Name).ThenBy(c => c.Id)
            .Select(c => new CategoryResponse(c.Id, c.Name, c.Slug, c.ParentId, c.CreatedAt, c.UpdatedAt))
            .ToPagedResultAsync(query, cancellationToken);
    }

    public async Task<CategoryResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Categories.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CategoryResponse(c.Id, c.Name, c.Slug, c.ParentId, c.CreatedAt, c.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Không tìm thấy danh mục.");

    public async Task<CategoryResponse> CreateAsync(CategoryRequest request, CancellationToken cancellationToken)
    {
        var (name, slug) = NormalizeInputs(request, currentSlug: null);
        await EnsureValidHierarchyAsync(id: null, request.ParentId, cancellationToken);
        await EnsureUniqueAsync(excludeId: null, name, slug, cancellationToken);

        var category = Category.Create(name, slug, request.ParentId, clock.UtcNow);
        db.Categories.Add(category);
        await SaveWithConflictHandlingAsync(cancellationToken);
        InvalidateCaches();
        return ToResponse(category);
    }

    public async Task<CategoryResponse> UpdateAsync(Guid id, CategoryRequest request, CancellationToken cancellationToken)
    {
        var category = await db.Categories.SingleOrDefaultAsync(c => c.Id == id, cancellationToken)
                       ?? throw new NotFoundException("Không tìm thấy danh mục.");

        var (name, slug) = NormalizeInputs(request, category.Slug);
        await EnsureValidHierarchyAsync(id, request.ParentId, cancellationToken);
        await EnsureUniqueAsync(id, name, slug, cancellationToken);

        category.Update(name, slug, request.ParentId, clock.UtcNow);
        await SaveWithConflictHandlingAsync(cancellationToken);
        InvalidateCaches();
        return ToResponse(category);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var category = await db.Categories.SingleOrDefaultAsync(c => c.Id == id, cancellationToken)
                       ?? throw new NotFoundException("Không tìm thấy danh mục.");

        if (await db.Categories.AnyAsync(c => c.ParentId == id, cancellationToken))
            throw new ConflictException("Không thể xóa danh mục đang có danh mục con.");

        db.Categories.Remove(category);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (CatalogDbErrors.IsForeignKeyViolation(ex))
        {
            throw new ConflictException("Không thể xóa danh mục đang được sử dụng.");
        }
        InvalidateCaches();
    }

    private void InvalidateCaches()
    {
        cache.Invalidate(CatalogCacheRegion.Categories);
        cache.Invalidate(CatalogCacheRegion.Books);
    }

    // currentSlug != null nghĩa là đang cập nhật: slug trống thì giữ slug cũ để không vỡ URL công khai khi đổi tên.
    private static (string Name, string Slug) NormalizeInputs(CategoryRequest request, string? currentSlug)
    {
        var name = request.Name.Trim();
        var slug = !string.IsNullOrWhiteSpace(request.Slug)
            ? request.Slug.Trim().ToLowerInvariant()
            : currentSlug ?? SlugGenerator.FromName(name);
        return (name, slug);
    }

    private async Task EnsureValidHierarchyAsync(Guid? id, Guid? parentId, CancellationToken cancellationToken)
    {
        if (parentId is not Guid targetParentId)
            return;

        if (id == targetParentId)
            throw new BusinessRuleException("Danh mục không thể là danh mục cha của chính nó.");

        var parent = await db.Categories.AsNoTracking()
                         .SingleOrDefaultAsync(c => c.Id == targetParentId, cancellationToken)
                     ?? throw new NotFoundException("Không tìm thấy danh mục cha.");

        if (parent.ParentId is not null)
            throw new BusinessRuleException("Danh mục chỉ hỗ trợ tối đa 2 cấp.");

        if (id is Guid currentId && await db.Categories.AnyAsync(c => c.ParentId == currentId, cancellationToken))
            throw new BusinessRuleException("Không thể chuyển danh mục đang có danh mục con thành danh mục con.");
    }

    private async Task EnsureUniqueAsync(Guid? excludeId, string name, string slug, CancellationToken cancellationToken)
    {
        var lowerName = name.ToLowerInvariant();
        if (await db.Categories.AnyAsync(c => c.Id != excludeId && c.Name.ToLower() == lowerName, cancellationToken))
            throw new ConflictException("Tên danh mục đã tồn tại.");

        if (await db.Categories.AnyAsync(c => c.Id != excludeId && c.Slug == slug, cancellationToken))
            throw new ConflictException("Slug danh mục đã tồn tại.");
    }

    private async Task SaveWithConflictHandlingAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (CatalogDbErrors.IsUniqueViolation(ex))
        {
            throw new ConflictException("Tên hoặc slug danh mục đã tồn tại.");
        }
    }

    private static CategoryResponse ToResponse(Category c) =>
        new(c.Id, c.Name, c.Slug, c.ParentId, c.CreatedAt, c.UpdatedAt);
}
