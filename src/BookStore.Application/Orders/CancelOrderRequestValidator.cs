using BookStore.Domain.Orders;
using FluentValidation;

namespace BookStore.Application.Orders;

public class CancelOrderRequestValidator : AbstractValidator<CancelOrderRequest>
{
    public CancelOrderRequestValidator()
    {
        RuleFor(x => x.Reason).MaximumLength(Order.CancelReasonMaxLength)
            .WithMessage($"Lý do hủy tối đa {Order.CancelReasonMaxLength} ký tự.");
    }
}
