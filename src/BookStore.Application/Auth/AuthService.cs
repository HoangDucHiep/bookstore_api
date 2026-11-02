using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Common.Security;
using BookStore.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BookStore.Application.Auth;

public class AuthService(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    IEmailOutbox emailOutbox,
    IClock clock,
    IOptions<AuthOptions> options) : IAuthService
{
    public const string ResendMessage =
        "Nếu email tồn tại và chưa được xác nhận, chúng tôi đã gửi lại email xác nhận.";

    private const string InvalidTokenMessage = "Token xác nhận không hợp lệ hoặc đã hết hạn.";

    private readonly AuthOptions _options = options.Value;

    public async Task<RegisterResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var email = EmailNormalizer.Normalize(request.Email);
        if (await db.Users.AnyAsync(u => u.Email == email, cancellationToken))
            throw new ConflictException("Email đã được đăng ký.");

        var now = clock.UtcNow;
        var user = User.Register(email, passwordHasher.Hash(request.Password), request.FullName.Trim(), now);
        db.Users.Add(user);
        QueueConfirmationEmail(user, now);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Hai request đăng ký cùng email chạy song song: unique index chặn request thứ hai.
            if (await db.Users.AsNoTracking().AnyAsync(u => u.Email == email, cancellationToken))
                throw new ConflictException("Email đã được đăng ký.");
            throw;
        }

        return new RegisterResponse(user.Id, user.Email,
            "Đăng ký thành công. Vui lòng kiểm tra email để xác nhận tài khoản.");
    }

    public async Task ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken)
    {
        var hash = SecureToken.Hash(request.Token);
        var token = await db.EmailTokens.SingleOrDefaultAsync(
            t => t.TokenHash == hash && t.Type == EmailTokenType.ConfirmEmail, cancellationToken);

        var now = clock.UtcNow;
        if (token is null || !token.IsUsable(now))
            throw new BusinessRuleException(InvalidTokenMessage);

        var user = await db.Users.SingleAsync(u => u.Id == token.UserId, cancellationToken);
        token.MarkUsed(now);
        user.ConfirmEmail();

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Hai request cùng dùng một token: UsedAt là concurrency token nên chỉ một request ghi được.
            throw new BusinessRuleException(InvalidTokenMessage);
        }
    }

    public async Task<MessageResponse> ResendConfirmationAsync(
        ResendConfirmationRequest request, CancellationToken cancellationToken)
    {
        var email = EmailNormalizer.Normalize(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, cancellationToken);

        if (user is { EmailConfirmed: false, IsActive: true })
        {
            var now = clock.UtcNow;
            var oldTokens = await db.EmailTokens
                .Where(t => t.UserId == user.Id && t.Type == EmailTokenType.ConfirmEmail && t.UsedAt == null)
                .ToListAsync(cancellationToken);
            foreach (var old in oldTokens)
                old.Revoke(now);

            QueueConfirmationEmail(user, now);
            await db.SaveChangesAsync(cancellationToken);
        }

        return new MessageResponse(ResendMessage);
    }

    /// <summary>Tạo token mới và đặt email vào outbox; chưa lưu, để cùng transaction với nghiệp vụ gọi.</summary>
    private void QueueConfirmationEmail(User user, DateTime now)
    {
        var rawToken = SecureToken.Generate();
        db.EmailTokens.Add(EmailToken.Create(
            user.Id, EmailTokenType.ConfirmEmail, SecureToken.Hash(rawToken), now, _options.ConfirmEmailTokenLifetime));

        var separator = _options.ConfirmEmailUrl.Contains('?') ? "&" : "?";
        emailOutbox.Enqueue(user.Email, "Xác nhận tài khoản BookStore", "confirm-email", new Dictionary<string, string>
        {
            ["FullName"] = user.FullName,
            ["ConfirmUrl"] = $"{_options.ConfirmEmailUrl}{separator}token={rawToken}",
        });
    }
}
