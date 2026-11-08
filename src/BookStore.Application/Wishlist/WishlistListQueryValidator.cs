using FluentValidation;

namespace BookStore.Application.Wishlist;

public class WishlistListQueryValidator : AbstractValidator<WishlistListQuery>
{
    public WishlistListQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}
