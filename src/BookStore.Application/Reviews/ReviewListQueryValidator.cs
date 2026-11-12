using FluentValidation;

namespace BookStore.Application.Reviews;

public class ReviewListQueryValidator : AbstractValidator<ReviewListQuery>
{
    public ReviewListQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Sort)
            .Must(ReviewSortBy.IsValid)
            .WithMessage("Kiểu sắp xếp không hợp lệ. Hỗ trợ: newest, rating.")
            .When(x => x.Sort is not null);
    }
}
