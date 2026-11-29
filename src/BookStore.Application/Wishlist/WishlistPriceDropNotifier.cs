using System.Globalization;
using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Wishlist;

public class WishlistPriceDropNotifier(IAppDbContext db, IEmailOutbox emailOutbox) : IWishlistPriceDropNotifier
{
    private const string TemplateName = "wishlist-price-drop";

    public async Task EnqueueIfPriceDroppedAsync(Book book, decimal previousSellingPrice, CancellationToken cancellationToken)
    {
        // Chỉ báo khi giá thật sự giảm: sửa mô tả, tăng giá hay lưu lại cùng giá không gửi gì, nên admin lưu nhiều lần không gây email trùng.
        // Sách ngừng bán không mua được nên báo giảm giá chỉ làm khách thất vọng.
        if (book.SellingPrice >= previousSellingPrice || book.IsDiscontinued)
            return;

        var recipients = await (
                from w in db.WishlistItems.AsNoTracking()
                join u in db.Users.AsNoTracking() on w.UserId equals u.Id
                where w.BookId == book.Id && u.EmailConfirmed && u.IsActive
                select new { u.Email, u.FullName })
            .ToListAsync(cancellationToken);

        foreach (var recipient in recipients)
        {
            emailOutbox.Enqueue(
                recipient.Email,
                $"BookStore - \"{book.Title}\" trong wishlist của bạn vừa giảm giá",
                TemplateName,
                new Dictionary<string, string>
                {
                    ["FullName"] = recipient.FullName,
                    ["BookTitle"] = book.Title,
                    ["OldPrice"] = FormatMoney(previousSellingPrice),
                    ["NewPrice"] = FormatMoney(book.SellingPrice),
                });
        }
    }

    // Định dạng cố định (dấu chấm ngăn nghìn) để không phụ thuộc culture/ICU của máy chạy, giống email đơn hàng.
    private static string FormatMoney(decimal amount) =>
        amount.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '.') + "đ";
}
