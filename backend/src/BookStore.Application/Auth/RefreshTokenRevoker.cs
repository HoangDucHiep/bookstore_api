using BookStore.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Auth;

public class RefreshTokenRevoker(IAppDbContext db) : IRefreshTokenRevoker
{
    public Task<int> RevokeAllAsync(Guid userId, DateTime now) =>
        db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), CancellationToken.None);
}
