using FluentValidation;

namespace BookStore.Application.Orders;

public class OrderListQueryValidator : AbstractValidator<OrderListQuery>
{
    public OrderListQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Status)
            .IsInEnum()
            .WithMessage("Trạng thái đơn hàng không hợp lệ.")
            .When(x => x.Status is not null);
    }
}
