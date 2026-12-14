using BookStore.Domain.Orders;

namespace BookStore.Application.Orders;

/// <summary>Chi tiết đơn hàng cho Admin gồm snapshot sản phẩm, địa chỉ, thanh toán, coupon và thông tin khách hàng.</summary>
public record AdminOrderDetailResponse(
    Guid Id,
    string OrderNumber,
    OrderStatus Status,
    PaymentMethod PaymentMethod,
    PaymentStatus PaymentStatus,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal ShippingFee,
    decimal Total,
    string? CouponCode,
    AdminOrderCustomerResponse Customer,
    OrderAddressResponse ShippingAddress,
    string? Note,
    DateTime? ExpiresAt,
    DateTime? PaidAt,
    DateTime? CancelledAt,
    string? CancelReason,
    IReadOnlyList<OrderItemResponse> Items,
    DateTime CreatedAt,
    DateTime UpdatedAt);
