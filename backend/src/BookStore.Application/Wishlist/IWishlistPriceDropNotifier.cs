using BookStore.Domain.Catalog;

namespace BookStore.Application.Wishlist;

public interface IWishlistPriceDropNotifier
{
    /// <summary>
    /// WISH-3: nếu giá bán của sách vừa giảm và sách còn bán, thêm email báo giảm giá vào outbox cho mỗi người có sách
    /// trong wishlist (đã xác nhận email, đang hoạt động). Không tự lưu: email commit cùng SaveChanges cập nhật sách.
    /// </summary>
    Task EnqueueIfPriceDroppedAsync(Book book, decimal previousSellingPrice, CancellationToken cancellationToken);
}
