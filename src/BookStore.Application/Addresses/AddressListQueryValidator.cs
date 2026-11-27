using FluentValidation;

namespace BookStore.Application.Addresses;

public class AddressListQueryValidator : AbstractValidator<AddressListQuery>
{
    public AddressListQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}
