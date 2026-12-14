namespace BookStore.Application.Maintenance;

/// <summary>Số dòng đã dọn theo từng nhóm trong một lượt chạy.</summary>
public record DataCleanupResult(
    int RefreshTokens,
    int EmailTokens,
    int SentEmails,
    int FailedEmails,
    int Books,
    int Coupons,
    int StalePayments)
{
    public int Total => RefreshTokens + EmailTokens + SentEmails + FailedEmails + Books + Coupons + StalePayments;
}

public interface IDataCleanupService
{
    Task<DataCleanupResult> CleanAsync(CancellationToken cancellationToken);
}
