using BookStore.Application.Auth;
using Microsoft.Extensions.Options;

namespace BookStore.Infrastructure.Auth;

/// <summary>Chặn app khởi động khi cấu hình JWT thiếu hoặc yếu.</summary>
public class JwtOptionsValidator : IValidateOptions<JwtOptions>
{
    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(options.Secret) || options.Secret.Length < JwtOptions.MinSecretLength)
            errors.Add($"Jwt:Secret (Jwt__Secret) phải có ít nhất {JwtOptions.MinSecretLength} ký tự.");
        if (string.IsNullOrWhiteSpace(options.Issuer))
            errors.Add("Thiếu Jwt:Issuer (Jwt__Issuer).");
        if (string.IsNullOrWhiteSpace(options.Audience))
            errors.Add("Thiếu Jwt:Audience (Jwt__Audience).");
        if (options.AccessTokenMinutes <= 0 || options.RefreshTokenDays <= 0)
            errors.Add("Jwt:AccessTokenMinutes và Jwt:RefreshTokenDays phải lớn hơn 0.");

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
