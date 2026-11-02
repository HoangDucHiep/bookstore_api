using FluentValidation;

namespace BookStore.Application.Auth;

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(320).EmailAddress()
            .WithMessage("Email không hợp lệ.");

        RuleFor(x => x.FullName).NotEmpty().MaximumLength(100);

        RuleFor(x => x.Password).NotEmpty()
            .MinimumLength(8).WithMessage("Mật khẩu phải có ít nhất 8 ký tự.")
            .MaximumLength(128)
            .Matches("[a-z]").WithMessage("Mật khẩu phải có ít nhất một chữ thường.")
            .Matches("[A-Z]").WithMessage("Mật khẩu phải có ít nhất một chữ hoa.")
            .Matches("[0-9]").WithMessage("Mật khẩu phải có ít nhất một chữ số.");
    }
}
