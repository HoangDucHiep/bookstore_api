using BookStore.Domain.Common;

namespace BookStore.Domain.Coupons;

/// <summary>
/// Bản ghi một khách đã dùng một Coupon cho một Order. OrderId nullable cho tới khi có Order (checkout);
/// bị xóa khi Coupon Release.
/// </summary>
public class CouponUsage
{
    private CouponUsage() { }

    public Guid Id { get; private set; }
    public Guid CouponId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? OrderId { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public DateTime UsedAt { get; private set; }

    public static CouponUsage Create(Guid couponId, Guid userId, Guid? orderId, decimal discountAmount, DateTime now)
    {
        if (couponId == Guid.Empty)
            throw new DomainException("Coupon không hợp lệ.");
        if (userId == Guid.Empty)
            throw new DomainException("Người dùng không hợp lệ.");
        if (discountAmount < 0)
            throw new DomainException("Số tiền giảm không được âm.");

        return new CouponUsage
        {
            Id = Guid.NewGuid(),
            CouponId = couponId,
            UserId = userId,
            OrderId = orderId,
            DiscountAmount = discountAmount,
            UsedAt = now,
        };
    }
}
