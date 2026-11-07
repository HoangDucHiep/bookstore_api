using System.Data.Common;
using BookStore.Application.Catalog.Books;
using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Coupons;
using BookStore.Domain.Shopping;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Carts;

public class CartService(IAppDbContext db, ICurrentUser currentUser, IClock clock, ICouponPreviewService couponPreview) : ICartService
{
    private const string UniqueViolation = "23505";

    public async Task<CartResponse> GetWithCouponAsync(string? couponCode, CancellationToken cancellationToken)
    {
        var cart = await GetAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(couponCode))
            return cart;

        // Subtotal chỉ tính từ các dòng hợp lệ trong DB, không nhận từ client.
        var preview = await couponPreview.PreviewAsync(couponCode, cart.Subtotal, RequireUserId(), cancellationToken);
        return cart with { CouponPreview = preview };
    }

    public async Task<CartResponse> GetAsync(CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var cartId = await db.Carts.AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => (Guid?)c.Id)
            .SingleOrDefaultAsync(cancellationToken);

        if (cartId is null)
            return new CartResponse(null, [], 0m, 0, false);

        // Bỏ global query filter (!IsDeleted) trên Book/BookAuthor/BookImage để item có sách đã xóa vẫn hiện và được đánh dấu Deleted.
        var rows = await (
            from item in db.CartItems.AsNoTracking()
            where item.CartId == cartId.Value
            join book in db.Books.IgnoreQueryFilters() on item.BookId equals book.Id
            orderby item.CreatedAt, item.Id
            select new
            {
                item.Id,
                item.BookId,
                book.Title,
                book.Slug,
                book.Price,
                book.DiscountPrice,
                book.Stock,
                book.IsDiscontinued,
                book.IsDeleted,
                item.Quantity,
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
            }).ToListAsync(cancellationToken);

        var items = rows.Select(r =>
        {
            var sellingPrice = r.DiscountPrice ?? r.Price;
            var invalidReason = GetInvalidReason(r.IsDeleted, r.IsDiscontinued, r.Quantity, r.Stock);
            var isValid = invalidReason is null;
            return new CartItemResponse(
                r.Id, r.BookId, r.Title, r.Slug, r.Price, r.DiscountPrice, sellingPrice,
                r.Quantity, r.Stock, sellingPrice * r.Quantity, isValid, invalidReason,
                r.PrimaryThumbnailUrl, r.Authors);
        }).ToList();

        var subtotal = items.Where(i => i.IsValid).Sum(i => i.LineTotal);
        var totalQuantity = items.Where(i => i.IsValid).Sum(i => i.Quantity);
        var hasInvalidItems = items.Any(i => !i.IsValid);

        return new CartResponse(cartId, items, subtotal, totalQuantity, hasInvalidItems);
    }

    public async Task<CartResponse> AddItemAsync(AddCartItemRequest request, CancellationToken cancellationToken)
    {
        await PutItemAsync(request.BookId, request.Quantity, incrementExisting: true, cancellationToken);
        return await GetAsync(cancellationToken);
    }

    // Idempotent: sách đã có trong giỏ thì giữ nguyên số lượng (không cộng dồn), nên gọi lại sau lỗi một phần vẫn an toàn.
    public async Task<CartResponse> EnsureItemAsync(Guid bookId, int quantity, CancellationToken cancellationToken)
    {
        await PutItemAsync(bookId, quantity, incrementExisting: false, cancellationToken);
        return await GetAsync(cancellationToken);
    }

    // Dùng chung cho AddItem (cộng dồn) và EnsureItem (giữ nguyên): cùng quy tắc tồn kho, giới hạn, ngừng bán/đã xóa.
    private async Task PutItemAsync(Guid bookId, int quantity, bool incrementExisting, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        var preview = await LoadBookStateAsync(bookId, includeDeleted: false, cancellationToken)
                      ?? throw new NotFoundException("Không tìm thấy sách.");
        EnsureCanHoldQuantity(preview.IsDiscontinued, preview.Stock, quantity,
            "Sách đã ngừng bán, không thể thêm vào giỏ hàng.");

        await EnsureCartExistsAsync(userId, cancellationToken);

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        var cart = await LockCartAsync(userId, cancellationToken)
                   ?? throw new NotFoundException("Không tìm thấy giỏ hàng.");

        var book = await LoadBookStateAsync(bookId, includeDeleted: false, cancellationToken)
                   ?? throw new NotFoundException("Không tìm thấy sách.");

        var existing = await db.CartItems
            .SingleOrDefaultAsync(i => i.CartId == cart.Id && i.BookId == bookId, cancellationToken);

        var newQuantity = existing is null ? quantity
            : incrementExisting ? existing.Quantity + quantity
            : existing.Quantity;
        EnsureCanHoldQuantity(book.IsDiscontinued, book.Stock, newQuantity,
            "Sách đã ngừng bán, không thể thêm vào giỏ hàng.");

        // Đã có sẵn và không cần cộng dồn: không có gì để ghi, dispose transaction sẽ rollback.
        if (existing is not null && !incrementExisting)
            return;

        var now = clock.UtcNow;
        if (existing is null)
            db.CartItems.Add(CartItem.Create(cart.Id, bookId, newQuantity, now));
        else
            existing.SetQuantity(newQuantity, now);

        cart.Touch(now);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            throw new ConflictException("Sách vừa được thêm vào giỏ bởi một yêu cầu khác, vui lòng thử lại.");
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<CartResponse> UpdateItemQuantityAsync(
        Guid bookId, UpdateCartItemRequest request, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        await using (var transaction = await db.BeginTransactionAsync(cancellationToken))
        {
            var cart = await LockCartAsync(userId, cancellationToken)
                       ?? throw new NotFoundException("Không tìm thấy sản phẩm trong giỏ hàng.");

            var item = await db.CartItems
                .SingleOrDefaultAsync(i => i.CartId == cart.Id && i.BookId == bookId, cancellationToken)
                ?? throw new NotFoundException("Không tìm thấy sản phẩm trong giỏ hàng.");

            var book = await LoadBookStateAsync(bookId, includeDeleted: true, cancellationToken);
            if (book is null || book.IsDeleted)
                throw new BusinessRuleException("Sách đã bị xóa, không thể cập nhật số lượng.");

            EnsureCanHoldQuantity(book.IsDiscontinued, book.Stock, request.Quantity,
                "Sách đã ngừng bán, không thể cập nhật số lượng.");

            var now = clock.UtcNow;
            item.SetQuantity(request.Quantity, now);
            cart.Touch(now);

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return await GetAsync(cancellationToken);
    }

    public async Task RemoveItemAsync(Guid bookId, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var cart = await db.Carts.SingleOrDefaultAsync(c => c.UserId == userId, cancellationToken)
                   ?? throw new NotFoundException("Không tìm thấy sản phẩm trong giỏ hàng.");

        var item = await db.CartItems
            .SingleOrDefaultAsync(i => i.CartId == cart.Id && i.BookId == bookId, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy sản phẩm trong giỏ hàng.");

        db.CartItems.Remove(item);
        cart.Touch(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ClearAsync(CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var cart = await db.Carts.SingleOrDefaultAsync(c => c.UserId == userId, cancellationToken);
        if (cart is null)
            return;

        var items = await db.CartItems.Where(i => i.CartId == cart.Id).ToListAsync(cancellationToken);
        if (items.Count == 0)
            return;

        db.CartItems.RemoveRange(items);
        cart.Touch(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureCartExistsAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await db.Carts.AsNoTracking().AnyAsync(c => c.UserId == userId, cancellationToken))
            return;

        var cart = Domain.Shopping.Cart.Create(userId, clock.UtcNow);
        db.Carts.Add(cart);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // Hai request đầu tiên chạy song song: giỏ đã được request kia tạo, gỡ bản đang track ở trạng thái Added.
            db.Carts.Remove(cart);
        }
    }

    // Khóa dòng Cart của user để các thao tác thêm/cập nhật song song chạy tuần tự, tránh cộng dồn sai hoặc vượt tồn kho.
    private Task<Domain.Shopping.Cart?> LockCartAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Carts
            .FromSqlInterpolated($"""SELECT * FROM "Carts" WHERE "UserId" = {userId} FOR UPDATE""")
            .SingleOrDefaultAsync(cancellationToken);

    private Guid RequireUserId() => currentUser.UserId ?? throw new UnauthorizedException("Chưa đăng nhập.");

    private sealed record BookState(bool IsDeleted, bool IsDiscontinued, int Stock);

    private Task<BookState?> LoadBookStateAsync(Guid bookId, bool includeDeleted, CancellationToken cancellationToken)
    {
        var query = includeDeleted ? db.Books.IgnoreQueryFilters() : db.Books;
        return query.AsNoTracking()
            .Where(b => b.Id == bookId)
            .Select(b => new BookState(b.IsDeleted, b.IsDiscontinued, b.Stock))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private static void EnsureCanHoldQuantity(bool isDiscontinued, int stock, int quantity, string discontinuedMessage)
    {
        if (isDiscontinued)
            throw new BusinessRuleException(discontinuedMessage);
        if (quantity > CartItem.MaxQuantity)
            throw new BusinessRuleException($"Số lượng mỗi sách trong giỏ tối đa là {CartItem.MaxQuantity}.");
        if (quantity > stock)
            throw new ConflictException($"Số lượng yêu cầu ({quantity}) vượt quá tồn kho hiện tại ({stock}).");
    }

    private static string? GetInvalidReason(bool isDeleted, bool isDiscontinued, int quantity, int stock)
    {
        if (isDeleted)
            return CartItemInvalidReasons.Deleted;
        if (isDiscontinued)
            return CartItemInvalidReasons.Discontinued;
        if (quantity > stock)
            return CartItemInvalidReasons.ExceedsStock;
        return null;
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is DbException { SqlState: UniqueViolation };
}
