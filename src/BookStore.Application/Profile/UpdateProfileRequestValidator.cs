using BookStore.Application.Common;
using FluentValidation;

namespace BookStore.Application.Profile;

public class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(100);
        // Phone là tùy chọn; chỉ kiểm định dạng khi có giá trị.
        RuleFor(x => x.Phone).MustBeVietnamPhone().When(x => !string.IsNullOrWhiteSpace(x.Phone));
    }
}
