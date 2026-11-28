using BookStore.Domain.Orders;

namespace BookStore.Application.Orders;

/// <summary>Đơn hàng cùng snapshot địa chỉ và các dòng hàng; số tiền là đồng nguyên do server tính.</summary>
public record OrderResponse(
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
    OrderAddressResponse ShippingAddress,
    string? Note,
    IReadOnlyList<OrderItemResponse> Items,
    DateTime? ExpiresAt,
    DateTime CreatedAt)
{
    public static OrderResponse From(Order o) => new(
        o.Id, o.OrderNumber, o.Status, o.PaymentMethod, o.PaymentStatus,
        o.Subtotal, o.DiscountAmount, o.ShippingFee, o.Total, o.CouponCode,
        new OrderAddressResponse(o.ReceiverName, o.ReceiverPhone, o.Province, o.District, o.Ward, o.Street),
        o.Note,
        o.Items.Select(i => new OrderItemResponse(i.BookId, i.BookTitleSnapshot, i.UnitPrice, i.Quantity, i.LineTotal)).ToList(),
        o.ExpiresAt, o.CreatedAt);
}
