using BookStore.Domain.Reviews;
using FluentValidation;

namespace BookStore.Application.Reviews;

public class ReviewRequestValidator : AbstractValidator<ReviewRequest>
{
    public ReviewRequestValidator()
    {
        RuleFor(x => x.Rating).InclusiveBetween(Review.MinRating, Review.MaxRating);
        RuleFor(x => x.Comment)
            .Must(c => c!.Trim().Length <= Review.CommentMaxLength)
            .WithMessage($"Nội dung đánh giá tối đa {Review.CommentMaxLength} ký tự.")
            .When(x => x.Comment is not null);
    }
}
