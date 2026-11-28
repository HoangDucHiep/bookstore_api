namespace BookStore.Application.Orders;

/// <summary>Kết quả tính tiền của đơn: <c>Total = Subtotal - Discount + ShippingFee</c>.</summary>
public record OrderTotals(decimal Subtotal, decimal Discount, decimal ShippingFee, decimal Total);
