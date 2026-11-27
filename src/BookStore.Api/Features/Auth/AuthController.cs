using BookStore.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BookStore.Api.Features.Auth;

[ApiController]
[Route("api/v1/auth")]
[EnableRateLimiting(RateLimitPolicies.Auth)]
public class AuthController(
    IAuthService authService,
    ISessionService sessionService,
    IPasswordService passwordService) : ControllerBase
{
    /// <summary>Đăng ký tài khoản mới và gửi email xác nhận.</summary>
    [HttpPost("register")]
    [ProducesResponseType<RegisterResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var response = await authService.RegisterAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    /// <summary>Xác nhận email bằng token trong email (dùng một lần, hết hạn sau 24 giờ).</summary>
    [HttpPost("confirm-email")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken)
    {
        await authService.ConfirmEmailAsync(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Gửi lại email xác nhận; luôn trả cùng một thông điệp dù email có tồn tại hay không.</summary>
    [HttpPost("resend-confirmation")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResendConfirmationAsync(
        ResendConfirmationRequest request, CancellationToken cancellationToken) =>
        Ok(await authService.ResendConfirmationAsync(request, cancellationToken));

    /// <summary>Đăng nhập; trả access token (15 phút) và refresh token (7 ngày).</summary>
    [HttpPost("login")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken) =>
        Ok(await sessionService.LoginAsync(request, cancellationToken));

    /// <summary>Đổi refresh token lấy cặp token mới; token cũ bị vô hiệu (rotation).</summary>
    [HttpPost("refresh")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken) =>
        Ok(await sessionService.RefreshAsync(request, cancellationToken));

    /// <summary>Đăng xuất bằng cách thu hồi refresh token.</summary>
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> LogoutAsync(RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        await sessionService.LogoutAsync(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Yêu cầu đặt lại mật khẩu; luôn trả cùng một thông điệp dù email có tồn tại hay không.</summary>
    [HttpPost("forgot-password")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ForgotPasswordAsync(
        ForgotPasswordRequest request, CancellationToken cancellationToken) =>
        Ok(await passwordService.ForgotPasswordAsync(request, cancellationToken));

    /// <summary>Đặt lại mật khẩu bằng token từ email (dùng một lần, hết hạn sau 30 phút).</summary>
    [HttpPost("reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ResetPasswordAsync(
        ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        await passwordService.ResetPasswordAsync(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Đổi mật khẩu cho người dùng đang đăng nhập.</summary>
    [Authorize]
    [HttpPost("change-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ChangePasswordAsync(
        ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        await passwordService.ChangePasswordAsync(request, cancellationToken);
        return NoContent();
    }
}
