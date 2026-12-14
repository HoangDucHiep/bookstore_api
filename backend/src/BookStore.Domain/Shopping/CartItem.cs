using BookStore.Domain.Common;

namespace BookStore.Domain.Shopping;

/// <summary>Một đầu sách cùng số lượng trong giỏ hàng (tối đa một dòng cho mỗi sách trong cùng giỏ).</summary>
public class CartItem
{
    public const int MinQuantity = 1;
    public const int MaxQuantity = 99;

    private CartItem() { }

    public Guid Id { get; private set; }
    public Guid CartId { get; private set; }
    public Guid BookId { get; private set; }
    public int Quantity { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static CartItem Create(Guid cartId, Guid bookId, int quantity, DateTime now)
    {
        if (cartId == Guid.Empty)
            throw new DomainException("Giỏ hàng không hợp lệ.");
        if (bookId == Guid.Empty)
            throw new DomainException("Sách không hợp lệ.");

        ValidateQuantity(quantity);

        return new CartItem
        {
            Id = Guid.NewGuid(),
            CartId = cartId,
            BookId = bookId,
            Quantity = quantity,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    public void SetQuantity(int quantity, DateTime now)
    {
        ValidateQuantity(quantity);
        Quantity = quantity;
        UpdatedAt = now;
    }

    private static void ValidateQuantity(int quantity)
    {
        if (quantity < MinQuantity || quantity > MaxQuantity)
            throw new DomainException($"Số lượng mỗi sách phải từ {MinQuantity} đến {MaxQuantity}.");
    }
}
