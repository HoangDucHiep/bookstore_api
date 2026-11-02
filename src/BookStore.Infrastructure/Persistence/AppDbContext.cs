using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Email;
using BookStore.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    public DbSet<EmailOutbox> EmailOutbox => Set<EmailOutbox>();
    public DbSet<User> Users => Set<User>();
    public DbSet<EmailToken> EmailTokens => Set<EmailToken>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
