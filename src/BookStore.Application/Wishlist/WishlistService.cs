using System.Data.Common;
using BookStore.Application.Carts;
using BookStore.Application.Catalog.Books;
using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Common.Models;
using BookStore.Domain.Shopping;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Wishlist;

public class WishlistService(IAppDbContext db, ICurrentUser currentUser, IClock clock, ICartService cartService)
    : IWishlistService
{
    private const string UniqueViolation = "23505";

    public async Task<PagedResult<WishlistItemResponse>> ListAsync(WishlistListQuery query, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var wishlist = db.WishlistItems.AsNoTracking().Where(w => w.UserId == userId);
        var total = await wishlist.CountAsync(cancellationToken);

        // Bỏ global query filter (!IsDeleted) trên Book/BookAuthor/BookImage để sách đã xóa vẫn hiện và được đánh dấu IsDeleted.
        var rows = await (
            from item in wishlist
            join book in db.Books.IgnoreQueryFilters() on item.BookId equals book.Id
            orderby item.AddedAt descending, item.Id
            select new
            {
                item.BookId,
                book.Title,
                book.Slug,
                book.Price,
                book.DiscountPrice,
                book.Stock,
                book.IsDiscontinued,
                book.IsDeleted,
                item.AddedAt,
                PrimaryThumbnailUrl = db.BookImages.IgnoreQueryFilters()
                    .Where(img => img.BookId == book.Id && img.IsPrimary)
                    .Select(img => img.ThumbnailUrl)
                    .FirstOrDefault(),
                Authors = db.Authors
                    .Where(a => db.Books.IgnoreQueryFilters()
                        .Where(b => b.Id == book.Id)
                        .SelectMany(b => b.BookAuthors)
                        .Any(ba => ba.AuthorId == a.Id))
                    .OrderBy(a => a.Name).ThenBy(a => a.Id)
                    .Select(a => new BookAuthorResponse(a.Id, a.Name))
                    .ToList(),
            })
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new WishlistItemResponse(
            r.BookId, r.Title, r.Slug, r.Price, r.DiscountPrice, r.DiscountPrice ?? r.Price,
            r.IsDiscontinued, r.IsDeleted, r.Stock > 0,
            !r.IsDeleted && !r.IsDiscontinued && r.Stock > 0,
            r.PrimaryThumbnailUrl, r.Authors, r.AddedAt)).ToList();

        return new PagedResult<WishlistItemResponse>(items, query.Page, query.PageSize, total);
    }

    public async Task AddItemAsync(AddWishlistItemRequest request, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        // Global query filter đã loại sách đã xóa nên sách xóa và sách không tồn tại cùng trả 404.
        if (!await db.Books.AsNoTracking().AnyAsync(b => b.Id == request.BookId, cancellationToken))
            throw new NotFoundException("Không tìm thấy sách.");

        if (await db.WishlistItems.AsNoTracking()
                .AnyAsync(w => w.UserId == userId && w.BookId == request.BookId, cancellationToken))
            return;

        var item = WishlistItem.Create(userId, request.BookId, clock.UtcNow);
        db.WishlistItems.Add(item);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // Hai request thêm cùng sách chạy song song: request kia đã thêm, coi như thành công và gỡ bản đang track.
            db.WishlistItems.Remove(item);
        }
    }

    public async Task RemoveItemAsync(Guid bookId, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        await db.WishlistItems.Where(w => w.UserId == userId && w.BookId == bookId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<CartResponse> MoveToCartAsync(
        Guid bookId, MoveToCartRequest request, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        if (!await db.WishlistItems.AsNoTracking().AnyAsync(w => w.UserId == userId && w.BookId == bookId, cancellationToken))
            throw new NotFoundException("Không tìm thấy sách trong wishlist.");

        // Thêm vào giỏ trước (idempotent, transaction riêng): nếu ném lỗi thì dòng wishlist còn nguyên;
        // nếu bước xóa bên dưới lỗi thì gọi lại không làm tăng số lượng trong giỏ.
        var cart = await cartService.EnsureItemAsync(bookId, request.Quantity, cancellationToken);

        await db.WishlistItems.Where(w => w.UserId == userId && w.BookId == bookId)
            .ExecuteDeleteAsync(cancellationToken);

        return cart;
    }

    private Guid RequireUserId() => currentUser.UserId ?? throw new UnauthorizedException("Chưa đăng nhập.");

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is DbException { SqlState: UniqueViolation };
}
