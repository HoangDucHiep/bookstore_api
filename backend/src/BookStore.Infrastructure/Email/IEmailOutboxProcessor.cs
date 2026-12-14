namespace BookStore.Infrastructure.Email;

/// <summary>Tách khỏi implementation để test worker mà không cần database.</summary>
public interface IEmailOutboxProcessor
{
    Task ProcessPendingAsync(CancellationToken cancellationToken);
}
