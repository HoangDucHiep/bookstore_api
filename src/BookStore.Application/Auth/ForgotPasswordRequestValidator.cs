using FluentValidation;

namespace BookStore.Application.Auth;

public class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator() =>
        RuleFor(x => x.Email).NotEmpty().MaximumLength(320).EmailAddress().WithMessage("Email không hợp lệ.");
}
