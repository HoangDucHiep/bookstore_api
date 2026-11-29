using FluentValidation;

namespace BookStore.Application.Reviews;

public class SetReviewVisibilityRequestValidator : AbstractValidator<SetReviewVisibilityRequest>
{
    public SetReviewVisibilityRequestValidator()
    {
        RuleFor(x => x.Status)
            .NotNull().WithMessage("Vui lòng chỉ định trạng thái hiển thị (status: Visible hoặc Hidden).")
            .IsInEnum().WithMessage("Trạng thái hiển thị chỉ nhận Visible hoặc Hidden.");
    }
}
