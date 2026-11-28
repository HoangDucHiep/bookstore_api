using BookStore.Application.Catalog;
using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Common.Models;
using BookStore.Domain.Coupons;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Coupons;

/// <summary>
/// CRUD coupon cho Admin. Xóa luôn là xóa mềm (IsDeleted) nên CouponUsage/Order cũ không bị ảnh hưởng.
/// Coupon đã có lượt dùng vẫn sửa được điều kiện/giá trị cho các đơn sau, nhưng không đổi được Code và Type (409).
/// </summary>
public class CouponService(IAppDbContext db, IClock clock) : ICouponService
{
    public Task<PagedResult<CouponResponse>> ListAsync(CouponListQuery query, CancellationToken cancellationToken)
    {
        var coupons = db.Coupons.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = CouponCode.Normalize(query.Search);
            coupons = coupons.Where(c => c.Code.Contains(term));
        }

        return coupons
            .OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Id)
            .Select(c => new CouponResponse(
                c.Id, c.Code, c.Type, c.Value, c.MinOrderAmount, c.MaxDiscountAmount, c.UsageLimit, c.UsedCount,
                c.PerUserLimit, c.StartsAt, c.ExpiresAt, c.IsActive, c.CreatedAt, c.UpdatedAt))
            .ToPagedResultAsync(query.Page, query.PageSize, cancellationToken);
    }

    public async Task<CouponResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        ToResponse(await db.Coupons.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, cancellationToken)
                   ?? throw new NotFoundException("Không tìm thấy coupon."));

    public async Task<CouponResponse> CreateAsync(CouponRequest request, CancellationToken cancellationToken)
    {
        var code = CouponCode.Normalize(request.Code);
        await EnsureCodeAvailableAsync(excludeId: null, code, cancellationToken);

        var coupon = Coupon.Create(
            code, request.Type, request.Value, request.MinOrderAmount, request.MaxDiscountAmount, request.UsageLimit,
            request.PerUserLimit, request.StartsAt.UtcDateTime, request.ExpiresAt.UtcDateTime, request.IsActive, clock.UtcNow);
        db.Coupons.Add(coupon);
        await SaveWithConflictHandlingAsync(cancellationToken);
        return ToResponse(coupon);
    }

    public async Task<CouponResponse> UpdateAsync(Guid id, CouponRequest request, CancellationToken cancellationToken)
    {
        var coupon = await db.Coupons.SingleOrDefaultAsync(c => c.Id == id, cancellationToken)
                     ?? throw new NotFoundException("Không tìm thấy coupon.");

        var code = CouponCode.Normalize(request.Code);
        await EnsureCodeAvailableAsync(id, code, cancellationToken);

        if ((code != coupon.Code || request.Type != coupon.Type) && await HasUsagesAsync(coupon, cancellationToken))
            throw new ConflictException("Coupon đã có lượt sử dụng nên không thể đổi mã hoặc loại; hãy tắt coupon (IsActive) và tạo mã mới.");

        coupon.Update(
            code, request.Type, request.Value, request.MinOrderAmount, request.MaxDiscountAmount, request.UsageLimit,
            request.PerUserLimit, request.StartsAt.UtcDateTime, request.ExpiresAt.UtcDateTime, request.IsActive, clock.UtcNow);
        await SaveWithConflictHandlingAsync(cancellationToken);
        return ToResponse(coupon);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var coupon = await db.Coupons.SingleOrDefaultAsync(c => c.Id == id, cancellationToken)
                     ?? throw new NotFoundException("Không tìm thấy coupon.");

        coupon.SoftDelete(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
    }

    private Task<bool> HasUsagesAsync(Coupon coupon, CancellationToken cancellationToken) =>
        coupon.UsedCount > 0
            ? Task.FromResult(true)
            : db.CouponUsages.AnyAsync(u => u.CouponId == coupon.Id, cancellationToken);

    private async Task EnsureCodeAvailableAsync(Guid? excludeId, string code, CancellationToken cancellationToken)
    {
        if (await db.Coupons.AnyAsync(c => c.Id != excludeId && c.Code == code, cancellationToken))
            throw new ConflictException("Mã coupon đã tồn tại.");
    }

    private async Task SaveWithConflictHandlingAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (CatalogDbErrors.IsUniqueViolation(ex))
        {
            throw new ConflictException("Mã coupon đã tồn tại.");
        }
    }

    private static CouponResponse ToResponse(Coupon c) =>
        new(c.Id, c.Code, c.Type, c.Value, c.MinOrderAmount, c.MaxDiscountAmount, c.UsageLimit, c.UsedCount,
            c.PerUserLimit, c.StartsAt, c.ExpiresAt, c.IsActive, c.CreatedAt, c.UpdatedAt);
}
