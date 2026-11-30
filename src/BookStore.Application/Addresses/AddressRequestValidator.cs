using BookStore.Application.Common;
using FluentValidation;

namespace BookStore.Application.Addresses;

public class AddressRequestValidator : AbstractValidator<AddressRequest>
{
    public AddressRequestValidator()
    {
        RuleFor(x => x.ReceiverName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Phone).NotEmpty().MustBeVietnamPhone();
        RuleFor(x => x.ProvinceCode).NotEmpty().MaximumLength(10);
        RuleFor(x => x.WardCode).NotEmpty().MaximumLength(10);
        RuleFor(x => x.AddressLine).NotEmpty().MaximumLength(200);
    }
}
