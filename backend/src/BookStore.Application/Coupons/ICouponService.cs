using BookStore.Application.Common.Models;

namespace BookStore.Application.Coupons;

public interface ICouponService
{
    Task<PagedResult<CouponResponse>> ListAsync(CouponListQuery query, CancellationToken cancellationToken);
    Task<CouponResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<CouponResponse> CreateAsync(CouponRequest request, CancellationToken cancellationToken);
    Task<CouponResponse> UpdateAsync(Guid id, CouponRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
