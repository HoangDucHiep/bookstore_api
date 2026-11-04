namespace BookStore.Application.Auth;

public interface IPasswordService
{
    /// <summary>Gửi email đặt lại mật khẩu (token hết hạn sau 30 phút). Luôn trả cùng thông điệp dù email có tồn tại hay không.</summary>
    Task<MessageResponse> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken);

    /// <summary>Đặt lại mật khẩu bằng token dùng một lần. Ném BusinessRuleException nếu token sai, đã dùng hoặc hết hạn.</summary>
    Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken);

    /// <summary>Đổi mật khẩu cho user đang đăng nhập. Ném BusinessRuleException nếu mật khẩu hiện tại không đúng.</summary>
    Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken);
}
