using FluentValidation;

namespace BookStore.Application.Catalog;

public class CatalogListQueryValidator : AbstractValidator<CatalogListQuery>
{
    public CatalogListQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(100).When(x => x.Search is not null);
    }
}
