using FluentValidation;

namespace BookStore.Application.Catalog.Books;

public class RelatedBooksQueryValidator : AbstractValidator<RelatedBooksQuery>
{
    public RelatedBooksQueryValidator()
    {
        RuleFor(x => x.Limit).InclusiveBetween(1, 100);
    }
}
