namespace BookStore.Application.Auth;

public interface ISessionService
{
    /// <summary>
    /// Đăng nhập. Sai email/mật khẩu: UnauthorizedException cùng một thông điệp.
    /// Đúng mật khẩu nhưng chưa xác nhận email hoặc bị khóa: ForbiddenException.
    /// </summary>
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Đổi refresh token lấy cặp token mới (rotation). Token đã bị thay thế mà còn được dùng lại
    /// thì thu hồi toàn bộ refresh token của user (ADR 0002) và ném UnauthorizedException.
    /// </summary>
    Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken);

    /// <summary>Thu hồi refresh token. Idempotent: token lạ hoặc đã thu hồi cũng thành công.</summary>
    Task LogoutAsync(RefreshTokenRequest request, CancellationToken cancellationToken);
}
