using BookStore.Application.Coupons;

namespace BookStore.Application.Carts;

/// <summary>
/// Giỏ hàng hiện tại của khách hàng.
/// <see cref="Subtotal"/> và <see cref="TotalQuantity"/> được tính theo Selling Price (<c>DiscountPrice ?? Price</c>)
/// và chỉ cộng các dòng hợp lệ (<see cref="CartItemResponse.IsValid"/> == <c>true</c>); các dòng không hợp lệ bị loại khỏi tạm tính.
/// </summary>
public record CartResponse(
    Guid? Id,
    IReadOnlyList<CartItemResponse> Items,
    decimal Subtotal,
    int TotalQuantity,
    bool HasInvalidItems,
    CouponPreviewResponse? CouponPreview = null);
