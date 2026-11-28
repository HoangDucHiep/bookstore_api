using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Shopping;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Carts;

internal static class CartLocking
{
    /// <summary>
    /// Khóa dòng Cart của user (SELECT ... FOR UPDATE) tới hết transaction hiện tại, để các thao tác song song
    /// trên cùng giỏ (thêm/cập nhật/checkout) chạy tuần tự. Phải gọi trong transaction.
    /// </summary>
    public static Task<Cart?> LockForUpdateAsync(this IAppDbContext db, Guid userId, CancellationToken cancellationToken) =>
        db.Carts
            .FromSqlInterpolated($"""SELECT * FROM "Carts" WHERE "UserId" = {userId} FOR UPDATE""")
            .SingleOrDefaultAsync(cancellationToken);
}
