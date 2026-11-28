namespace BookStore.Application.Orders;

/// <summary>Tính Subtotal → Discount → ShippingFee → Total ở server; thuần túy, không I/O.</summary>
public static class OrderPricing
{
    /// <param name="subtotal">Tổng tiền sách theo Selling Price lấy từ DB.</param>
    /// <param name="discount">Tiền giảm của coupon (đã chặn không âm và không vượt subtotal); coupon chỉ giảm tiền sách.</param>
    public static OrderTotals Calculate(decimal subtotal, decimal discount, ShippingOptions shipping)
    {
        if (subtotal < 0)
            throw new ArgumentOutOfRangeException(nameof(subtotal), "Tạm tính không được âm.");
        if (discount < 0 || discount > subtotal)
            throw new ArgumentOutOfRangeException(nameof(discount), "Giảm giá phải nằm trong khoảng từ 0 đến tạm tính.");

        // PRD: miễn phí ship khi tạm tính SAU giảm đạt ngưỡng. Phí ship không bao giờ bị coupon giảm.
        var booksAfterDiscount = subtotal - discount;
        var shippingFee = booksAfterDiscount >= shipping.FreeThreshold ? 0m : shipping.Fee;
        return new OrderTotals(subtotal, discount, shippingFee, booksAfterDiscount + shippingFee);
    }
}
