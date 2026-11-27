using BookStore.Application.Common.Interfaces;

namespace BookStore.IntegrationTests.Infrastructure;

public class FakeClock(DateTime utcNow) : IClock
{
    public DateTime UtcNow { get; set; } = utcNow;
}
