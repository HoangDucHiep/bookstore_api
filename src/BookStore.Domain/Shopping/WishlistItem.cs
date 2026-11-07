using BookStore.Domain.Common;

namespace BookStore.Domain.Shopping;

/// <summary>Một sách khách hàng muốn theo dõi (mỗi cặp user + sách tối đa một dòng); không ảnh hưởng tồn kho hay giá.</summary>
public class WishlistItem
{
    private WishlistItem() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid BookId { get; private set; }
    public DateTime AddedAt { get; private set; }

    public static WishlistItem Create(Guid userId, Guid bookId, DateTime now)
    {
        if (userId == Guid.Empty)
            throw new DomainException("Người dùng không hợp lệ.");
        if (bookId == Guid.Empty)
            throw new DomainException("Sách không hợp lệ.");

        return new WishlistItem { Id = Guid.NewGuid(), UserId = userId, BookId = bookId, AddedAt = now };
    }
}
