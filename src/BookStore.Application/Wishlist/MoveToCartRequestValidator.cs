using BookStore.Domain.Shopping;
using FluentValidation;

namespace BookStore.Application.Wishlist;

public class MoveToCartRequestValidator : AbstractValidator<MoveToCartRequest>
{
    public MoveToCartRequestValidator() =>
        RuleFor(x => x.Quantity).InclusiveBetween(CartItem.MinQuantity, CartItem.MaxQuantity);
}
