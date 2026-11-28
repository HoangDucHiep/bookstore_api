using BookStore.Domain.Coupons;
using BookStore.Domain.Orders;
using FluentValidation;

namespace BookStore.Application.Orders;

public class CheckoutRequestValidator : AbstractValidator<CheckoutRequest>
{
    public CheckoutRequestValidator()
    {
        RuleFor(x => x.AddressId).NotEmpty().WithMessage("Vui lòng chọn địa chỉ giao hàng.");
        RuleFor(x => x.PaymentMethod).NotNull().WithMessage("Vui lòng chọn phương thức thanh toán.")
            .IsInEnum().WithMessage("Phương thức thanh toán không hợp lệ.");
        RuleFor(x => x.CouponCode).MaximumLength(Coupon.CodeMaxLength).WithMessage($"Mã giảm giá tối đa {Coupon.CodeMaxLength} ký tự.");
        RuleFor(x => x.Note).MaximumLength(Order.NoteMaxLength).WithMessage($"Ghi chú tối đa {Order.NoteMaxLength} ký tự.");
    }
}
