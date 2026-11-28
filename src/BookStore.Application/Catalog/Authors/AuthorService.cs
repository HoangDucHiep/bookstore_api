using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Common.Models;
using BookStore.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Catalog.Authors;

public class AuthorService(IAppDbContext db, IClock clock, ICatalogCache cache) : IAuthorService
{
    public Task<PagedResult<AuthorResponse>> ListAsync(CatalogListQuery query, CancellationToken cancellationToken)
    {
        var authors = db.Authors.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            authors = authors.Where(a => a.Name.ToLower().Contains(term));
        }

        return authors
            .OrderBy(a => a.Name).ThenBy(a => a.Id)
            .Select(a => new AuthorResponse(a.Id, a.Name, a.Bio, a.CreatedAt, a.UpdatedAt))
            .ToPagedResultAsync(query, cancellationToken);
    }

    public async Task<AuthorResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Authors.AsNoTracking()
            .Where(a => a.Id == id)
            .Select(a => new AuthorResponse(a.Id, a.Name, a.Bio, a.CreatedAt, a.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Không tìm thấy tác giả.");

    public async Task<AuthorResponse> CreateAsync(AuthorRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        await EnsureUniqueNameAsync(excludeId: null, name, cancellationToken);

        var author = Author.Create(name, request.Bio, clock.UtcNow);
        db.Authors.Add(author);
        await SaveWithConflictHandlingAsync(cancellationToken);
        return ToResponse(author);
    }

    public async Task<AuthorResponse> UpdateAsync(Guid id, AuthorRequest request, CancellationToken cancellationToken)
    {
        var author = await db.Authors.SingleOrDefaultAsync(a => a.Id == id, cancellationToken)
                     ?? throw new NotFoundException("Không tìm thấy tác giả.");

        var name = request.Name.Trim();
        await EnsureUniqueNameAsync(id, name, cancellationToken);

        author.Update(name, request.Bio, clock.UtcNow);
        await SaveWithConflictHandlingAsync(cancellationToken);
        cache.Invalidate(CatalogCacheRegion.Books);
        return ToResponse(author);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var author = await db.Authors.SingleOrDefaultAsync(a => a.Id == id, cancellationToken)
                     ?? throw new NotFoundException("Không tìm thấy tác giả.");

        db.Authors.Remove(author);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (CatalogDbErrors.IsForeignKeyViolation(ex))
        {
            throw new ConflictException("Không thể xóa tác giả đang được sử dụng.");
        }
        cache.Invalidate(CatalogCacheRegion.Books);
    }

    private async Task EnsureUniqueNameAsync(Guid? excludeId, string name, CancellationToken cancellationToken)
    {
        var lowerName = name.ToLowerInvariant();
        if (await db.Authors.AnyAsync(a => a.Id != excludeId && a.Name.ToLower() == lowerName, cancellationToken))
            throw new ConflictException("Tên tác giả đã tồn tại.");
    }

    private async Task SaveWithConflictHandlingAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (CatalogDbErrors.IsUniqueViolation(ex))
        {
            throw new ConflictException("Tên tác giả đã tồn tại.");
        }
    }

    private static AuthorResponse ToResponse(Author a) =>
        new(a.Id, a.Name, a.Bio, a.CreatedAt, a.UpdatedAt);
}
