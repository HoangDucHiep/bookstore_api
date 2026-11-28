namespace BookStore.Application.Coupons;

public record CouponListQuery(int Page = 1, int PageSize = 20, string? Search = null);
