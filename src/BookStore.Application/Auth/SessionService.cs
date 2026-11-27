using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Common.Security;
using BookStore.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BookStore.Application.Auth;

public class SessionService(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    IClock clock,
    IOptions<JwtOptions> options) : ISessionService
{
    public const string InvalidCredentialsMessage = "Email hoặc mật khẩu không đúng.";
    public const string InvalidRefreshTokenMessage = "Refresh token không hợp lệ hoặc đã hết hạn.";

    private readonly TimeSpan _refreshLifetime = TimeSpan.FromDays(options.Value.RefreshTokenDays);

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var email = EmailNormalizer.Normalize(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, cancellationToken);

        // Email không tồn tại vẫn tốn một lần verify để thời gian phản hồi không lộ email có trong hệ thống.
        var passwordOk = passwordHasher.Verify(user?.PasswordHash ?? passwordHasher.DummyHash, request.Password);
        if (user is null || !passwordOk)
            throw new UnauthorizedException(InvalidCredentialsMessage);

        // Chỉ nói rõ lý do sau khi mật khẩu đúng, nên không giúp dò email.
        if (!user.EmailConfirmed)
            throw new ForbiddenException("Vui lòng xác nhận email trước khi đăng nhập.");
        if (!user.IsActive)
            throw new ForbiddenException("Tài khoản đã bị khóa.");

        var response = IssueTokens(user, clock.UtcNow, out _);
        await db.SaveChangesAsync(cancellationToken);
        return response;
    }

    public async Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        var hash = SecureToken.Hash(request.RefreshToken);
        var token = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (token is null)
            throw new UnauthorizedException(InvalidRefreshTokenMessage);

        var now = clock.UtcNow;
        if (token.WasReplaced)
        {
            await RevokeAllAsync(token.UserId, now);
            throw new UnauthorizedException(InvalidRefreshTokenMessage);
        }

        if (!token.IsActive(now))
            throw new UnauthorizedException(InvalidRefreshTokenMessage);

        var user = await db.Users.SingleAsync(u => u.Id == token.UserId, cancellationToken);
        if (!user.CanSignIn)
        {
            token.Revoke(now);
            try
            {
                // Không cho client hủy giữa chừng: token của tài khoản bị khóa phải được thu hồi.
                await db.SaveChangesAsync(CancellationToken.None);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Một refresh song song vừa thay token này, token mới có thể còn sống: thu hồi hết.
                await RevokeAllAsync(token.UserId, now);
            }

            throw new UnauthorizedException(InvalidRefreshTokenMessage);
        }

        var response = IssueTokens(user, now, out var newHash);
        token.Rotate(newHash, now);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Hai request cùng dùng một token: request thua coi như dùng lại token đã bị thay (ADR 0002).
            await RevokeAllAsync(token.UserId, now);
            throw new UnauthorizedException(InvalidRefreshTokenMessage);
        }

        return response;
    }

    public async Task LogoutAsync(RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        var hash = SecureToken.Hash(request.RefreshToken);
        var token = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (token is null)
            return;

        token.Revoke(clock.UtcNow);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Một refresh song song vừa thay token này nên token mới (do request đó phát hành) vẫn còn sống;
            // logout phải thu hồi hết thay vì báo thành công giả.
            await RevokeAllAsync(token.UserId, clock.UtcNow);
        }
    }

    /// <summary>Tạo access + refresh token mới; refresh token được thêm vào context, chưa lưu.</summary>
    private AuthResponse IssueTokens(User user, DateTime now, out string refreshHash)
    {
        var rawRefresh = SecureToken.Generate();
        refreshHash = SecureToken.Hash(rawRefresh);
        var refresh = RefreshToken.Create(user.Id, refreshHash, now, _refreshLifetime);
        db.RefreshTokens.Add(refresh);

        var access = tokenService.CreateAccessToken(user);
        return new AuthResponse(access.Value, access.ExpiresAt, rawRefresh, refresh.ExpiresAt);
    }

    /// <summary>Một câu UPDATE duy nhất nên cũng thu hồi được token vừa được request song song phát hành.</summary>
    /// <summary>Cố ý không nhận CancellationToken: client ngắt kết nối cũng không được làm dở việc thu hồi.</summary>
    private Task<int> RevokeAllAsync(Guid userId, DateTime now) =>
        db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), CancellationToken.None);
}
