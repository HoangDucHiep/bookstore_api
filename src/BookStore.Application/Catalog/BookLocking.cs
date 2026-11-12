using BookStore.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Catalog;

internal static class BookLocking
{
    /// <summary>
    /// Khóa dòng Book (SELECT ... FOR UPDATE) tới hết transaction hiện tại để mọi thao tác review trên cùng sách chạy tuần tự.
    /// Chỉ khóa đúng một dòng Books nên không tạo vòng chờ với checkout/hủy đơn (chúng khóa Order rồi Books theo Id tăng dần,
    /// còn thao tác review không khóa Order). QUY TẮC cho ticket ẩn/hiện review của Admin (#25): khóa Book bằng hàm này TRƯỚC,
    /// rồi mới đổi cờ Hidden, rồi gọi IBookRatingService.RecalculateAsync. Trả false khi không có sách (hoặc sách đã xóa mềm mà <paramref name="includeDeleted"/> là false).
    /// </summary>
    public static async Task<bool> TryLockBookForUpdateAsync(
        this IAppDbContext db, Guid bookId, bool includeDeleted, CancellationToken cancellationToken)
    {
        // Chỉ chiếu cột cần thiết: dòng khóa không được nạp thành entity vì SELECT * không có cột xmin.
        var locked = await db.Books
            .FromSqlInterpolated($"""SELECT * FROM "Books" WHERE "Id" = {bookId} FOR UPDATE""")
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Select(b => new { b.Id, b.IsDeleted })
            .SingleOrDefaultAsync(cancellationToken);
        return locked is not null && (includeDeleted || !locked.IsDeleted);
    }
}
