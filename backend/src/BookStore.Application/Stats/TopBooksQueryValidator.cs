using FluentValidation;

namespace BookStore.Application.Stats;

public class TopBooksQueryValidator : AbstractValidator<TopBooksQuery>
{
    public TopBooksQueryValidator() => RuleFor(x => x.Limit).InclusiveBetween(1, 50);
}
