using BookStore.Domain.Common;

namespace BookStore.Domain.Users;

/// <summary>Token gửi qua email (xác nhận, đặt lại mật khẩu). Chỉ lưu hash; dùng một lần, có hạn.</summary>
public class EmailToken
{
    private EmailToken() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public EmailTokenType Type { get; private set; }
    public string TokenHash { get; private set; } = "";
    public DateTime ExpiresAt { get; private set; }
    public DateTime? UsedAt { get; private set; }

    public static EmailToken Create(Guid userId, EmailTokenType type, string tokenHash, DateTime now, TimeSpan lifetime) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        Type = type,
        TokenHash = tokenHash,
        ExpiresAt = now + lifetime,
    };

    public bool IsUsable(DateTime now) => UsedAt is null && now < ExpiresAt;

    public void MarkUsed(DateTime now)
    {
        if (!IsUsable(now))
            throw new DomainException("Token đã được dùng hoặc đã hết hạn.");
        UsedAt = now;
    }

    /// <summary>Vô hiệu hóa token chưa dùng (vd khi phát hành token mới thay thế).</summary>
    public void Revoke(DateTime now) => UsedAt ??= now;
}
