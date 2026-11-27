using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Common.Security;
using BookStore.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BookStore.Application.Auth;

public class PasswordService(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    IEmailOutbox emailOutbox,
    ICurrentUser currentUser,
    IClock clock,
    IOptions<AuthOptions> options) : IPasswordService
{
    public const string ForgotPasswordMessage =
        "Nếu email tồn tại trong hệ thống, chúng tôi đã gửi hướng dẫn đặt lại mật khẩu.";

    private const string InvalidResetTokenMessage = "Token đặt lại mật khẩu không hợp lệ hoặc đã hết hạn.";

    private readonly AuthOptions _options = options.Value;

    public async Task<MessageResponse> ForgotPasswordAsync(
        ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        var email = EmailNormalizer.Normalize(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, cancellationToken);

        if (user is { IsActive: true })
        {
            var now = clock.UtcNow;
            var oldTokens = await db.EmailTokens
                .Where(t => t.UserId == user.Id && t.Type == EmailTokenType.ResetPassword && t.UsedAt == null)
                .ToListAsync(cancellationToken);
            foreach (var old in oldTokens)
                old.Revoke(now);

            QueueResetPasswordEmail(user, now);
            await db.SaveChangesAsync(cancellationToken);
        }

        return new MessageResponse(ForgotPasswordMessage);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        var hash = SecureToken.Hash(request.Token);
        var token = await db.EmailTokens.SingleOrDefaultAsync(
            t => t.TokenHash == hash && t.Type == EmailTokenType.ResetPassword, cancellationToken);

        var now = clock.UtcNow;
        if (token is null || !token.IsUsable(now))
            throw new BusinessRuleException(InvalidResetTokenMessage);

        var user = await db.Users.SingleAsync(u => u.Id == token.UserId, cancellationToken);
        token.MarkUsed(now);
        user.ChangePassword(passwordHasher.Hash(request.NewPassword));

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Hai request cùng dùng một token: UsedAt là concurrency token nên chỉ một request ghi được.
            throw new BusinessRuleException(InvalidResetTokenMessage);
        }

        await RevokeAllRefreshTokensAsync(user.Id, now);
    }

    public async Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Chưa xác thực.");
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new UnauthorizedException("Phiên đăng nhập không hợp lệ.");

        if (!passwordHasher.Verify(user.PasswordHash, request.CurrentPassword))
            throw new BusinessRuleException("Mật khẩu hiện tại không đúng.");

        user.ChangePassword(passwordHasher.Hash(request.NewPassword));
        await db.SaveChangesAsync(cancellationToken);
        await RevokeAllRefreshTokensAsync(user.Id, clock.UtcNow);
    }

    private void QueueResetPasswordEmail(User user, DateTime now)
    {
        var rawToken = SecureToken.Generate();
        db.EmailTokens.Add(EmailToken.Create(
            user.Id, EmailTokenType.ResetPassword, SecureToken.Hash(rawToken), now, _options.ResetPasswordTokenLifetime));

        var separator = _options.ResetPasswordUrl.Contains('?') ? "&" : "?";
        emailOutbox.Enqueue(user.Email, "Đặt lại mật khẩu BookStore", "reset-password", new Dictionary<string, string>
        {
            ["FullName"] = user.FullName,
            ["ResetUrl"] = $"{_options.ResetPasswordUrl}{separator}token={rawToken}",
        });
    }

    /// <summary>Thu hồi toàn bộ refresh token đang hoạt động sau khi đổi/đặt lại mật khẩu.</summary>
    private Task<int> RevokeAllRefreshTokensAsync(Guid userId, DateTime now) =>
        db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), CancellationToken.None);
}
