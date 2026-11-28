using BookStore.Domain.Common;

namespace BookStore.Domain.Shopping;

/// <summary>Giỏ hàng của một khách hàng (mỗi user tối đa một giỏ); không giữ chỗ tồn kho.</summary>
public class Cart
{
    private readonly List<CartItem> _items = [];

    private Cart() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public IReadOnlyCollection<CartItem> Items => _items;

    public static Cart Create(Guid userId, DateTime now)
    {
        if (userId == Guid.Empty)
            throw new DomainException("Người dùng không hợp lệ.");

        return new Cart
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    public void Touch(DateTime now) => UpdatedAt = now;
}
