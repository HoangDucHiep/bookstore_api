using BookStore.Domain.Shopping;
using FluentValidation;

namespace BookStore.Application.Carts;

public class UpdateCartItemRequestValidator : AbstractValidator<UpdateCartItemRequest>
{
    public UpdateCartItemRequestValidator()
    {
        RuleFor(x => x.Quantity).InclusiveBetween(CartItem.MinQuantity, CartItem.MaxQuantity);
    }
}
