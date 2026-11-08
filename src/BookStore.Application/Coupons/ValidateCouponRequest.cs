namespace BookStore.Application.Coupons;

/// <summary>Chỉ nhận mã; subtotal luôn lấy từ giỏ hàng phía server, không tin giá trị từ client.</summary>
public record ValidateCouponRequest(string Code);
