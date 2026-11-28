using FluentValidation;

namespace BookStore.Application.Reviews;

public class SetReviewVisibilityRequestValidator : AbstractValidator<SetReviewVisibilityRequest>
{
    public SetReviewVisibilityRequestValidator()
    {
        RuleFor(x => x.IsHidden).NotNull().WithMessage("Vui lòng chỉ định trạng thái ẩn/hiện (isHidden).");
    }
}
