using FluentValidation;

namespace BookStore.Application.Auth;

public class ConfirmEmailRequestValidator : AbstractValidator<ConfirmEmailRequest>
{
    public ConfirmEmailRequestValidator() => RuleFor(x => x.Token).NotEmpty().MaximumLength(200);
}
