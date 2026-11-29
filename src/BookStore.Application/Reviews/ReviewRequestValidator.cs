using BookStore.Domain.Reviews;
using FluentValidation;

namespace BookStore.Application.Reviews;

public class ReviewRequestValidator : AbstractValidator<ReviewRequest>
{
    public ReviewRequestValidator()
    {
        RuleFor(x => x.Rating).InclusiveBetween(Review.MinRating, Review.MaxRating);
        RuleFor(x => x.Title)
            .Must(t => t!.Trim().Length <= Review.TitleMaxLength)
            .WithMessage($"Tiêu đề đánh giá tối đa {Review.TitleMaxLength} ký tự.")
            .When(x => x.Title is not null);
        RuleFor(x => x.Content)
            .Must(c => c!.Trim().Length <= Review.ContentMaxLength)
            .WithMessage($"Nội dung đánh giá tối đa {Review.ContentMaxLength} ký tự.")
            .When(x => x.Content is not null);
    }
}
