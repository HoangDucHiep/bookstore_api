using FluentValidation;

namespace BookStore.Application.Catalog.Books;

public class FeaturedBooksQueryValidator : AbstractValidator<FeaturedBooksQuery>
{
    public FeaturedBooksQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}
