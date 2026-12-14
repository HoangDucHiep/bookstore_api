using FluentValidation;

namespace BookStore.Application.Orders;

public class AdminOrderListQueryValidator : AbstractValidator<AdminOrderListQuery>
{
    public AdminOrderListQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Status).IsInEnum().When(x => x.Status is not null);
        RuleFor(x => x.PaymentStatus).IsInEnum().When(x => x.PaymentStatus is not null);
        RuleFor(x => x.OrderNumber).MaximumLength(32).When(x => x.OrderNumber is not null);
    }
}
