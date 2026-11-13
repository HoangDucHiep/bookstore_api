namespace BookStore.Application.Orders;

/// <summary>Hết hạn đúng một đơn trong một transaction riêng.</summary>
public interface IOrderExpirer
{
    /// <summary>
    /// True nếu đơn vừa được chuyển sang Expired (kèm hoàn kho, Coupon Release, email); false nếu đơn không còn đủ điều kiện
    /// khi đã khóa (đã trả tiền, đã hủy, đã hết hạn trước đó, hoặc không còn tồn tại).
    /// </summary>
    Task<bool> ExpireAsync(Guid orderId, CancellationToken cancellationToken);
}
