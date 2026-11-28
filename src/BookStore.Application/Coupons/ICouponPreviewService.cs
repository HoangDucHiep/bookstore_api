namespace BookStore.Application.Coupons;

public interface ICouponPreviewService
{
    /// <summary>Xem trước coupon cho <paramref name="userId"/> trên <paramref name="subtotal"/> do server tính; chỉ đọc.</summary>
    Task<CouponPreviewResponse> PreviewAsync(string code, decimal subtotal, Guid userId, CancellationToken cancellationToken);
}
