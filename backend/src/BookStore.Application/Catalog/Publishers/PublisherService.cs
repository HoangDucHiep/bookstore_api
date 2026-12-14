using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Common.Models;
using BookStore.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Catalog.Publishers;

public class PublisherService(IAppDbContext db, IClock clock, ICatalogCache cache) : IPublisherService
{
    public Task<PagedResult<PublisherResponse>> ListAsync(CatalogListQuery query, CancellationToken cancellationToken)
    {
        var publishers = db.Publishers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            publishers = publishers.Where(p => p.Name.ToLower().Contains(term));
        }

        return publishers
            .OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Select(p => new PublisherResponse(p.Id, p.Name, p.CreatedAt, p.UpdatedAt))
            .ToPagedResultAsync(query, cancellationToken);
    }

    public async Task<PublisherResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Publishers.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new PublisherResponse(p.Id, p.Name, p.CreatedAt, p.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Không tìm thấy nhà xuất bản.");

    public async Task<PublisherResponse> CreateAsync(PublisherRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        await EnsureUniqueNameAsync(excludeId: null, name, cancellationToken);

        var publisher = Publisher.Create(name, clock.UtcNow);
        db.Publishers.Add(publisher);
        await SaveWithConflictHandlingAsync(cancellationToken);
        return ToResponse(publisher);
    }

    public async Task<PublisherResponse> UpdateAsync(Guid id, PublisherRequest request, CancellationToken cancellationToken)
    {
        var publisher = await db.Publishers.SingleOrDefaultAsync(p => p.Id == id, cancellationToken)
                        ?? throw new NotFoundException("Không tìm thấy nhà xuất bản.");

        var name = request.Name.Trim();
        await EnsureUniqueNameAsync(id, name, cancellationToken);

        publisher.Update(name, clock.UtcNow);
        await SaveWithConflictHandlingAsync(cancellationToken);
        cache.Invalidate(CatalogCacheRegion.Books);
        return ToResponse(publisher);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var publisher = await db.Publishers.SingleOrDefaultAsync(p => p.Id == id, cancellationToken)
                        ?? throw new NotFoundException("Không tìm thấy nhà xuất bản.");

        db.Publishers.Remove(publisher);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (CatalogDbErrors.IsForeignKeyViolation(ex))
        {
            throw new ConflictException("Không thể xóa nhà xuất bản đang được sử dụng.");
        }
        cache.Invalidate(CatalogCacheRegion.Books);
    }

    private async Task EnsureUniqueNameAsync(Guid? excludeId, string name, CancellationToken cancellationToken)
    {
        var lowerName = name.ToLowerInvariant();
        if (await db.Publishers.AnyAsync(p => p.Id != excludeId && p.Name.ToLower() == lowerName, cancellationToken))
            throw new ConflictException("Tên nhà xuất bản đã tồn tại.");
    }

    private async Task SaveWithConflictHandlingAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (CatalogDbErrors.IsUniqueViolation(ex))
        {
            throw new ConflictException("Tên nhà xuất bản đã tồn tại.");
        }
    }

    private static PublisherResponse ToResponse(Publisher p) =>
        new(p.Id, p.Name, p.CreatedAt, p.UpdatedAt);
}
