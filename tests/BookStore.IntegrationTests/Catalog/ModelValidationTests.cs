using BookStore.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStore.IntegrationTests.Catalog;

public class ModelValidationTests
{
    [Fact]
    public void BuildingModel_LogsNoQueryFilterWarnings()
    {
        var logs = new List<string>();
        using var loggerFactory = LoggerFactory.Create(b => b.AddProvider(new CapturingProvider(logs)));
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=model_only")
            .UseLoggerFactory(loggerFactory)
            .Options;

        using var db = new AppDbContext(options);
        _ = db.Model;

        logs.Should().BeEmpty();
    }

    private sealed class CapturingProvider(List<string> logs) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new CapturingLogger(logs);
        public void Dispose() { }
    }

    private sealed class CapturingLogger(List<string> logs) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel >= LogLevel.Warning)
                logs.Add(formatter(state, exception));
        }
    }
}
