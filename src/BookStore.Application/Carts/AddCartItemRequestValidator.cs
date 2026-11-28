using BookStore.Domain.Shopping;
using FluentValidation;

namespace BookStore.Application.Carts;

public class AddCartItemRequestValidator : AbstractValidator<AddCartItemRequest>
{
    public AddCartItemRequestValidator()
    {
        RuleFor(x => x.BookId).NotEmpty();
        RuleFor(x => x.Quantity).InclusiveBetween(CartItem.MinQuantity, CartItem.MaxQuantity);
    }
}
