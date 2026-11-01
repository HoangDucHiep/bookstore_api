namespace BookStore.Application.Common.Interfaces;

/// <summary>Nguồn thời gian (UTC) có thể thay thế trong test.</summary>
public interface IClock
{
    DateTime UtcNow { get; }
}
