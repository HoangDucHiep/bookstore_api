using FluentValidation;

namespace BookStore.Application.Auth;

public class ResendConfirmationRequestValidator : AbstractValidator<ResendConfirmationRequest>
{
    public ResendConfirmationRequestValidator() =>
        RuleFor(x => x.Email).NotEmpty().MaximumLength(320).EmailAddress().WithMessage("Email không hợp lệ.");
}
