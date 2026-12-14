using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Coupons;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Coupons;

public class CouponPreviewService(IAppDbContext db, IClock clock) : ICouponPreviewService
{
    public async Task<CouponPreviewResponse> PreviewAsync(
        string code, decimal subtotal, Guid userId, CancellationToken cancellationToken)
    {
        var normalized = CouponCode.Normalize(code);

        // Chỉ đọc: không tăng UsedCount ở đây. Việc tăng nguyên tử có điều kiện (AGENTS 5.2) thuộc về checkout (#17).
        var coupon = await db.Coupons.AsNoTracking()
            .SingleOrDefaultAsync(c => c.Code == normalized, cancellationToken);

        if (coupon is null)
            return Rejected(normalized, subtotal, CouponRejectionReasons.NotFound, "Không tìm thấy mã giảm giá.");

        var userUsageCount = coupon.PerUserLimit > 0
            ? await db.CouponUsages.CountAsync(u => u.CouponId == coupon.Id && u.UserId == userId, cancellationToken)
            : 0;

        var evaluation = CouponEvaluator.Evaluate(coupon, subtotal, userUsageCount, clock.UtcNow);
        return evaluation.IsValid
            ? new CouponPreviewResponse(normalized, true, evaluation.Discount, subtotal - evaluation.Discount, null, null)
            : Rejected(normalized, subtotal, evaluation.Reason!, evaluation.Message!);
    }

    private static CouponPreviewResponse Rejected(string code, decimal subtotal, string reason, string message) =>
        new(code, false, 0m, subtotal, reason, message);
}
