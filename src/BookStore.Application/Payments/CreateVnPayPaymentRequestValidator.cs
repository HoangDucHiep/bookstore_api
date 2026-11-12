using FluentValidation;

namespace BookStore.Application.Payments;

public class CreateVnPayPaymentRequestValidator : AbstractValidator<CreateVnPayPaymentRequest>
{
    public CreateVnPayPaymentRequestValidator() =>
        RuleFor(x => x.OrderId).NotEmpty().WithMessage("Vui lòng chọn đơn hàng cần thanh toán.");
}
