using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Email;
using BookStore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStore.Infrastructure.Email;

public interface IEmailOutboxProcessor
{
    Task ProcessPendingAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Gửi một lô email Pending đã đến hạn. Mỗi email lưu kết quả riêng nên một email lỗi không ảnh hưởng email khác.
/// Có thể gửi trùng nếu app chết giữa lúc gửi và lúc lưu (at-least-once).
/// </summary>
public class EmailOutboxProcessor(
    AppDbContext db,
    IEmailSender sender,
    IClock clock,
    IOptions<EmailOptions> options,
    ILogger<EmailOutboxProcessor> logger) : IEmailOutboxProcessor
{
    public async Task ProcessPendingAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var due = await db.EmailOutbox
            .Where(e => e.Status == EmailStatus.Pending && e.ScheduledAt <= now)
            .OrderBy(e => e.ScheduledAt)
            .Take(options.Value.BatchSize)
            .ToListAsync(cancellationToken);

        foreach (var email in due)
        {
            try
            {
                await sender.SendAsync(email.ToEmail, email.Subject, email.Body, cancellationToken);
                email.MarkSent(clock.UtcNow);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                email.RegisterFailure(ex.Message, clock.UtcNow);
                logger.LogWarning(ex, "Gửi email {EmailId} thất bại (lần {RetryCount}), trạng thái {Status}",
                    email.Id, email.RetryCount, email.Status);
            }

            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
