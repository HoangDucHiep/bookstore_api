using System.Text.RegularExpressions;
using BookStore.Domain.Coupons;
using FluentValidation;

namespace BookStore.Application.Coupons;

public partial class CouponRequestValidator : AbstractValidator<CouponRequest>
{
    public CouponRequestValidator()
    {
        // Mã được chuẩn hóa (trim + chữ hoa) trước khi kiểm tra định dạng nên nhập chữ thường vẫn hợp lệ.
        RuleFor(x => x.Code).NotEmpty()
            .Must(code => CodeFormat().IsMatch(CouponCode.Normalize(code)))
            .WithMessage($"Mã coupon dài {Coupon.CodeMinLength}-{Coupon.CodeMaxLength} ký tự, chỉ gồm chữ, số, dấu gạch ngang và gạch dưới.");

        RuleFor(x => x.Type).IsInEnum();

        RuleFor(x => x.Value).Must(IsWholeMoney).WithMessage("Giá trị phải là số đồng nguyên.");
        RuleFor(x => x.Value).InclusiveBetween(1, 100)
            .When(x => x.Type == CouponType.Percent)
            .WithMessage("Coupon phần trăm phải có giá trị từ 1 đến 100.");
        RuleFor(x => x.Value).GreaterThan(0).LessThanOrEqualTo(Coupon.MaxMoney)
            .When(x => x.Type == CouponType.FixedAmount)
            .WithMessage("Coupon số tiền cố định phải có giá trị lớn hơn 0.");

        RuleFor(x => x.MinOrderAmount).InclusiveBetween(0, Coupon.MaxMoney).Must(IsWholeMoney)
            .WithMessage("Giá trị đơn tối thiểu phải là số đồng nguyên không âm.");

        RuleFor(x => x.MaxDiscountAmount).Null()
            .When(x => x.Type != CouponType.Percent)
            .WithMessage("Mức giảm tối đa chỉ áp dụng cho coupon phần trăm.");
        RuleFor(x => x.MaxDiscountAmount!.Value).GreaterThan(0).LessThanOrEqualTo(Coupon.MaxMoney)
            .Must(IsWholeMoney)
            .When(x => x.MaxDiscountAmount is not null)
            .OverridePropertyName(nameof(CouponRequest.MaxDiscountAmount))
            .WithMessage("Mức giảm tối đa phải là số đồng nguyên lớn hơn 0.");

        RuleFor(x => x.UsageLimit!.Value).GreaterThanOrEqualTo(0)
            .When(x => x.UsageLimit is not null)
            .OverridePropertyName(nameof(CouponRequest.UsageLimit));
        RuleFor(x => x.PerUserLimit).GreaterThanOrEqualTo(0);

        RuleFor(x => x.ExpiresAt).GreaterThan(x => x.StartsAt)
            .WithMessage("Thời điểm hết hạn phải sau thời điểm bắt đầu.");
    }

    private static bool IsWholeMoney(decimal value) => value == decimal.Truncate(value);

    [GeneratedRegex("^[A-Z0-9_-]{3,32}$")]
    private static partial Regex CodeFormat();
}
