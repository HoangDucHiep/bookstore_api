using BookStore.Domain.Common;

namespace BookStore.Domain.Users;

/// <summary>Refresh token của một phiên đăng nhập. Chỉ lưu hash SHA-256; xoay vòng (rotation) mỗi lần dùng.</summary>
public class RefreshToken
{
    private RefreshToken() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = "";
    public DateTime CreatedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }

    /// <summary>Hash của token thay thế khi bị rotation; khác null nghĩa là token này đã được dùng một lần.</summary>
    public string? ReplacedByTokenHash { get; private set; }

    public static RefreshToken Create(Guid userId, string tokenHash, DateTime now, TimeSpan lifetime) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        TokenHash = tokenHash,
        CreatedAt = now,
        ExpiresAt = now + lifetime,
    };

    public bool IsActive(DateTime now) => RevokedAt is null && now < ExpiresAt;

    /// <summary>Token đã bị rotation thay thế; nếu còn được gửi lên thì nghi bị đánh cắp.</summary>
    public bool WasReplaced => ReplacedByTokenHash is not null;

    /// <summary>Đánh dấu đã dùng và trỏ sang token thay thế.</summary>
    public void Rotate(string newTokenHash, DateTime now)
    {
        if (!IsActive(now))
            throw new DomainException("Refresh token đã bị thu hồi hoặc hết hạn.");
        RevokedAt = now;
        ReplacedByTokenHash = newTokenHash;
    }

    /// <summary>Thu hồi token (logout); không làm gì nếu đã thu hồi.</summary>
    public void Revoke(DateTime now) => RevokedAt ??= now;
}
