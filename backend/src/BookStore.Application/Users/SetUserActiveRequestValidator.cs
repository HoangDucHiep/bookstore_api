using FluentValidation;

namespace BookStore.Application.Users;

public class SetUserActiveRequestValidator : AbstractValidator<SetUserActiveRequest>
{
    public SetUserActiveRequestValidator()
    {
        RuleFor(x => x.IsActive).NotNull().WithMessage("Vui lòng chỉ định trạng thái tài khoản (isActive).");
    }
}
