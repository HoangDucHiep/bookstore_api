using FluentValidation;

namespace BookStore.Application.Auth;

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(320).EmailAddress()
            .WithMessage("Email không hợp lệ.");

        RuleFor(x => x.FullName).NotEmpty().MaximumLength(100);

        RuleFor(x => x.Password).StrongPassword();
    }
}
