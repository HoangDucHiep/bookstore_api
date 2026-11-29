using FluentValidation;

namespace BookStore.Application.Emails;

public class AdminEmailOutboxQueryValidator : AbstractValidator<AdminEmailOutboxQuery>
{
    public AdminEmailOutboxQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Status).IsInEnum().When(x => x.Status is not null);
    }
}
