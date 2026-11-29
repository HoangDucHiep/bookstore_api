using BookStore.Domain.Orders;
using FluentValidation;

namespace BookStore.Application.Orders;

public class UpdateOrderStatusRequestValidator : AbstractValidator<UpdateOrderStatusRequest>
{
    // Pending → Processing chỉ do IPN, Expired chỉ do job nền (PRD, "Order status flow"), nên admin không đặt được hai trạng thái đó.
    private static readonly OrderStatus[] AdminTargets = [OrderStatus.Shipping, OrderStatus.Completed, OrderStatus.Cancelled];

    public UpdateOrderStatusRequestValidator()
    {
        RuleFor(x => x.Status)
            .NotNull().WithMessage("Vui lòng chọn trạng thái mới (status).")
            .Must(s => s is null || AdminTargets.Contains(s.Value))
            .WithMessage("Admin chỉ chuyển được đơn sang Shipping, Completed hoặc Cancelled.");

        RuleFor(x => x.Reason)
            .Null().When(x => x.Status != OrderStatus.Cancelled)
            .WithMessage("Lý do (reason) chỉ dùng khi hủy đơn.");

        RuleFor(x => x.Reason).MaximumLength(Order.CancelReasonMaxLength)
            .WithMessage($"Lý do hủy tối đa {Order.CancelReasonMaxLength} ký tự.");
    }
}
