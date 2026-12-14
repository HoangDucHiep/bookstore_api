using FluentValidation;

namespace BookStore.Application.Common;

/// <summary>Quy tắc số điện thoại Việt Nam dùng chung cho các validator.</summary>
public static class PhoneRules
{
    // 0xxxxxxxxx hoặc +84xxxxxxxxx (9 chữ số sau đầu số).
    public const string Pattern = @"^(0|\+84)[0-9]{9}\z";

    public static IRuleBuilderOptions<T, string?> MustBeVietnamPhone<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Matches(Pattern).WithMessage("Số điện thoại không hợp lệ (dạng 0xxxxxxxxx hoặc +84xxxxxxxxx).");
}
