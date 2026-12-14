using FluentValidation;

namespace BookStore.Application.Coupons;

public class CouponListQueryValidator : AbstractValidator<CouponListQuery>
{
    public CouponListQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(64).When(x => x.Search is not null);
    }
}
