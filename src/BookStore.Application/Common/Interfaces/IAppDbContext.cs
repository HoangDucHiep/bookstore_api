using BookStore.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Common.Interfaces;

/// <summary>Cổng truy cập dữ liệu cho service; AppDbContext (Infrastructure) cài đặt.</summary>
public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<EmailToken> EmailTokens { get; }
    DbSet<RefreshToken> RefreshTokens { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
