using FluentValidation;

namespace BookStore.Application.Catalog.Authors;

public class AuthorRequestValidator : AbstractValidator<AuthorRequest>
{
    public AuthorRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Bio).MaximumLength(2000).When(x => x.Bio is not null);
    }
}
