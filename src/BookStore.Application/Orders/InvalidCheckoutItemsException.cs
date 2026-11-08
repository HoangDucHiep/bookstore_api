using BookStore.Application.Common.Exceptions;

namespace BookStore.Application.Orders;

/// <summary>Giỏ có item không hợp lệ (ngừng bán, đã xóa, vượt tồn kho): từ chối cả checkout (409), body liệt kê từng item.</summary>
public class InvalidCheckoutItemsException(IReadOnlyList<InvalidCheckoutItem> items)
    : ConflictException("Giỏ hàng có sản phẩm không thể đặt mua, vui lòng kiểm tra lại giỏ hàng."), IProblemExtensions
{
    public IReadOnlyList<InvalidCheckoutItem> Items { get; } = items;

    public IReadOnlyDictionary<string, object?> Extensions { get; } =
        new Dictionary<string, object?> { ["invalidItems"] = items };
}
