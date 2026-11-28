using FluentValidation;

namespace BookStore.Application.Wishlist;

public class AddWishlistItemRequestValidator : AbstractValidator<AddWishlistItemRequest>
{
    public AddWishlistItemRequestValidator() => RuleFor(x => x.BookId).NotEmpty();
}
