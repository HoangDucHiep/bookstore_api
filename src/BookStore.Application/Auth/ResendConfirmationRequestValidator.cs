using FluentValidation;

namespace BookStore.Application.Auth;

public class ResendConfirmationRequestValidator : AbstractValidator<ResendConfirmationRequest>
{
    public ResendConfirmationRequestValidator() =>
        RuleFor(x => x.Email).ValidEmail();
}
