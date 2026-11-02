namespace BookStore.Application.Auth;

public interface IAuthService
{
    /// <summary>Đăng ký tài khoản và đặt email xác nhận vào outbox. Ném ConflictException nếu email trùng.</summary>
    Task<RegisterResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);

    /// <summary>Xác nhận email. Ném BusinessRuleException nếu token sai, đã dùng hoặc hết hạn.</summary>
    Task ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken);

    /// <summary>Luôn trả cùng một kết quả dù email có tồn tại hay không.</summary>
    Task<MessageResponse> ResendConfirmationAsync(ResendConfirmationRequest request, CancellationToken cancellationToken);
}
