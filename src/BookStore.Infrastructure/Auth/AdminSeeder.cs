using BookStore.Application.Auth;
using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStore.Infrastructure.Auth;

/// <summary>Tạo tài khoản Admin từ cấu hình nếu chưa có. Idempotent; không bao giờ ghi mật khẩu vào log.</summary>
public class AdminSeeder(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    IClock clock,
    IOptions<AdminOptions> options,
    ILogger<AdminSeeder> logger)
{
    private const int MinPasswordLength = 8;

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var config = options.Value;
        if (string.IsNullOrWhiteSpace(config.Email) || string.IsNullOrEmpty(config.Password))
        {
            logger.LogInformation("Không cấu hình Admin__Email/Admin__Password, bỏ qua seed Admin.");
            return;
        }

        if (config.Password.Length < MinPasswordLength)
            throw new InvalidOperationException($"Admin__Password phải có ít nhất {MinPasswordLength} ký tự.");

        var email = EmailNormalizer.Normalize(config.Email);
        if (await db.Users.AnyAsync(u => u.Email == email, cancellationToken))
        {
            logger.LogInformation("Admin {Email} đã tồn tại, bỏ qua seed.", email);
            return;
        }

        db.Users.Add(User.CreateAdmin(email, passwordHasher.Hash(config.Password), "Administrator", clock.UtcNow));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Đã seed Admin {Email}.", email);
        }
        catch (DbUpdateException)
        {
            // Hai instance khởi động cùng lúc: unique index chặn bản ghi thứ hai, kết quả vẫn đúng.
            if (!await db.Users.AsNoTracking().AnyAsync(u => u.Email == email, cancellationToken))
                throw;
            logger.LogInformation("Admin {Email} vừa được instance khác seed.", email);
        }
    }
}
