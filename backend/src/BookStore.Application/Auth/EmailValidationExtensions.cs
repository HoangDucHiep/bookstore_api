using FluentValidation;

namespace BookStore.Application.Auth;

public static class EmailValidationExtensions
{
    public static IRuleBuilderOptions<T, string> ValidEmail<T>(this IRuleBuilder<T, string> ruleBuilder) =>
        ruleBuilder.NotEmpty().MaximumLength(320).EmailAddress().WithMessage("Email không hợp lệ.");
}
