using BookStore.Application.Common.Interfaces;

namespace BookStore.Infrastructure.Common;

public class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
