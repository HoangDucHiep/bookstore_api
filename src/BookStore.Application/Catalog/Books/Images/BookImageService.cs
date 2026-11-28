using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStore.Application.Catalog.Books.Images;

/// <summary>
/// Mọi thao tác ghi đều khóa dòng Book (SELECT ... FOR UPDATE) trong transaction, nên các request song song
/// trên cùng một sách chạy tuần tự: giới hạn 6 ảnh và "đúng một ảnh chính" không thể bị vượt.
/// </summary>
public class BookImageService(
    IAppDbContext db,
    IFileStorage storage,
    IImageProcessor imageProcessor,
    IClock clock,
    ILogger<BookImageService> logger) : IBookImageService
{
    public async Task<BookImageResponse> UploadAsync(Guid bookId, Stream content, CancellationToken cancellationToken)
    {
        var bytes = await ImageUploadRules.ReadValidatedAsync(content, cancellationToken);
        // Decode + resize tốn CPU nên làm trước khi giữ khóa dòng Book.
        var processed = await imageProcessor.ProcessAsync(bytes, cancellationToken);

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await LockBookAsync(bookId, cancellationToken);

        var existing = await db.BookImages.Where(i => i.BookId == bookId)
            .Select(i => i.SortOrder).ToListAsync(cancellationToken);
        if (existing.Count >= BookImage.MaxPerBook)
            throw new BusinessRuleException($"Mỗi sách chỉ có tối đa {BookImage.MaxPerBook} ảnh.");

        var name = Guid.NewGuid();
        string? url = null;
        string? thumbnailUrl = null;
        try
        {
            await using (var main = new MemoryStream(processed.Main))
                url = await storage.SaveAsync($"books/{name}.webp", main, "image/webp", cancellationToken);
            await using (var thumbnail = new MemoryStream(processed.Thumbnail))
                thumbnailUrl = await storage.SaveAsync($"books/{name}-thumb.webp", thumbnail, "image/webp", cancellationToken);
            var image = BookImage.Create(
                bookId, url, thumbnailUrl,
                sortOrder: existing.Count == 0 ? 0 : existing.Max() + 1,
                isPrimary: existing.Count == 0,
                clock.UtcNow);
            db.BookImages.Add(image);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToResponse(image);
        }
        catch
        {
            // DB không ghi được thì không để file mồ côi trên storage.
            await DeleteFilesBestEffortAsync(url, thumbnailUrl);
            throw;
        }
    }

    public async Task<IReadOnlyList<BookImageResponse>> ListAsync(Guid bookId, CancellationToken cancellationToken)
    {
        if (!await db.Books.AnyAsync(b => b.Id == bookId, cancellationToken))
            throw new NotFoundException("Không tìm thấy sách.");

        return await db.BookImages.AsNoTracking().Where(i => i.BookId == bookId)
            .OrderBy(i => i.SortOrder).ThenBy(i => i.CreatedAt).ThenBy(i => i.Id)
            .Select(i => new BookImageResponse(i.Id, i.Url, i.ThumbnailUrl, i.IsPrimary, i.SortOrder))
            .ToListAsync(cancellationToken);
    }

    public Task<IReadOnlyList<BookImageResponse>> SetPrimaryAsync(Guid bookId, Guid imageId, CancellationToken cancellationToken) =>
        InLockedBookAsync(bookId, async (images, ct) =>
        {
            var target = images.SingleOrDefault(i => i.Id == imageId)
                         ?? throw new NotFoundException("Không tìm thấy ảnh.");
            if (target.IsPrimary)
                return;

            // Phải lưu việc bỏ ảnh chính cũ TRƯỚC khi đặt ảnh chính mới, nếu không unique index một phần sẽ báo trùng.
            foreach (var current in images.Where(i => i.IsPrimary))
                current.ClearPrimary(clock.UtcNow);
            await db.SaveChangesAsync(ct);
            target.MakePrimary(clock.UtcNow);
            await db.SaveChangesAsync(ct);
        }, cancellationToken);

    public Task<IReadOnlyList<BookImageResponse>> ReorderAsync(
        Guid bookId, ReorderBookImagesRequest request, CancellationToken cancellationToken) =>
        InLockedBookAsync(bookId, async (images, ct) =>
        {
            if (request.ImageIds.Count != images.Count || !request.ImageIds.All(id => images.Any(i => i.Id == id)))
                throw new BusinessRuleException("Danh sách ảnh phải gồm đúng toàn bộ ảnh hiện có của sách.");

            for (var order = 0; order < request.ImageIds.Count; order++)
                images.Single(i => i.Id == request.ImageIds[order]).MoveTo(order, clock.UtcNow);
            await db.SaveChangesAsync(ct);
        }, cancellationToken);

    public async Task DeleteAsync(Guid bookId, Guid imageId, CancellationToken cancellationToken)
    {
        string url, thumbnailUrl;
        await using (var transaction = await db.BeginTransactionAsync(cancellationToken))
        {
            await LockBookAsync(bookId, cancellationToken);
            var images = await LoadImagesAsync(bookId, cancellationToken);
            var target = images.SingleOrDefault(i => i.Id == imageId)
                         ?? throw new NotFoundException("Không tìm thấy ảnh.");
            (url, thumbnailUrl) = (target.Url, target.ThumbnailUrl);

            db.BookImages.Remove(target);
            await db.SaveChangesAsync(cancellationToken);

            if (target.IsPrimary)
            {
                var next = images.Where(i => i.Id != target.Id)
                    .OrderBy(i => i.SortOrder).ThenBy(i => i.CreatedAt).ThenBy(i => i.Id)
                    .FirstOrDefault();
                if (next is not null)
                {
                    next.MakePrimary(clock.UtcNow);
                    await db.SaveChangesAsync(cancellationToken);
                }
            }
            await transaction.CommitAsync(cancellationToken);
        }

        // Chỉ xóa file sau khi DB đã commit; lỗi storage không làm hỏng request vì record đã mất.
        await DeleteFilesBestEffortAsync(url, thumbnailUrl);
    }

    private async Task<IReadOnlyList<BookImageResponse>> InLockedBookAsync(
        Guid bookId, Func<List<BookImage>, CancellationToken, Task> work, CancellationToken cancellationToken)
    {
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await LockBookAsync(bookId, cancellationToken);
        var images = await LoadImagesAsync(bookId, cancellationToken);
        await work(images, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return images.OrderBy(i => i.SortOrder).ThenBy(i => i.CreatedAt).ThenBy(i => i.Id).Select(ToResponse).ToList();
    }

    // Sách không tồn tại hoặc đã xóa mềm (query filter) đều là 404.
    private async Task LockBookAsync(Guid bookId, CancellationToken cancellationToken)
    {
        var found = await db.Books
            .FromSqlInterpolated($"""SELECT * FROM "Books" WHERE "Id" = {bookId} FOR UPDATE""")
            .Select(b => b.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (found == Guid.Empty)
            throw new NotFoundException("Không tìm thấy sách.");
    }

    private Task<List<BookImage>> LoadImagesAsync(Guid bookId, CancellationToken cancellationToken) =>
        db.BookImages.Where(i => i.BookId == bookId).ToListAsync(cancellationToken);

    private async Task DeleteFilesBestEffortAsync(params string?[] urls)
    {
        foreach (var url in urls.OfType<string>())
        {
            try
            {
                await storage.DeleteAsync(url, CancellationToken.None);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Không xóa được file ảnh {Url} trên storage", url);
            }
        }
    }

    private static BookImageResponse ToResponse(BookImage i) =>
        new(i.Id, i.Url, i.ThumbnailUrl, i.IsPrimary, i.SortOrder);
}
