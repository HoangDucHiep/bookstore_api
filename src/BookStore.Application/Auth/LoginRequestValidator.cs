using FluentValidation;

namespace BookStore.Application.Auth;

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(320);
        // Không kiểm tra độ mạnh: chỉ cần có giá trị, tránh lộ quy tắc mật khẩu qua lỗi đăng nhập.
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}
