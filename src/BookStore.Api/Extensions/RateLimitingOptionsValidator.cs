using Microsoft.Extensions.Options;

namespace BookStore.Api.Extensions;

/// <summary>
/// Kiểm tra cấu hình rate limiting khi khởi động. Việc tắt limiter chỉ được phép ở Development/Testing
/// để một giá trị cấu hình sai không âm thầm mở toang các endpoint auth ở môi trường thật.
/// </summary>
public sealed class RateLimitingOptionsValidator(IHostEnvironment environment) : IValidateOptions<RateLimitingOptions>
{
    public ValidateOptionsResult Validate(string? name, RateLimitingOptions options)
    {
        var canDisable = environment.IsDevelopment() || environment.IsEnvironment("Testing");
        var errors = new List<string>();

        if (!options.Enabled && !canDisable)
            errors.Add("RateLimiting:Enabled=false chỉ được phép ở Development/Testing.");

        if (options.AuthPermitLimit <= 0)
            errors.Add($"RateLimiting:AuthPermitLimit phải là số nguyên dương (hiện là {options.AuthPermitLimit}); không thể tắt auth limiter bằng giá trị 0.");

        if (options.GlobalPermitLimit < 0 || (options.GlobalPermitLimit == 0 && !canDisable))
            errors.Add($"RateLimiting:GlobalPermitLimit phải là số nguyên dương (hiện là {options.GlobalPermitLimit}); giá trị 0 (tắt limiter) chỉ được phép ở Development/Testing.");

        if (options.CouponValidatePermitLimit <= 0)
            errors.Add($"RateLimiting:CouponValidatePermitLimit phải là số nguyên dương (hiện là {options.CouponValidatePermitLimit}).");

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
