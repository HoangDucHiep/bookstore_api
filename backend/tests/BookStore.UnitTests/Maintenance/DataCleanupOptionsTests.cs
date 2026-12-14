using BookStore.Application.Maintenance;
using FluentAssertions;

namespace BookStore.UnitTests.Maintenance;

public class DataCleanupOptionsTests
{
    [Fact]
    public void IsValid_Defaults_ReturnsTrue()
    {
        new DataCleanupOptions().IsValid().Should().BeTrue();
    }

    [Theory]
    [InlineData(nameof(DataCleanupOptions.IntervalMinutes), 0)]
    [InlineData(nameof(DataCleanupOptions.BatchSize), 0)]
    [InlineData(nameof(DataCleanupOptions.BatchSize), DataCleanupOptions.MaxBatchSize + 1)]
    [InlineData(nameof(DataCleanupOptions.TokenRetentionDays), 0)]
    [InlineData(nameof(DataCleanupOptions.OutboxSentRetentionDays), -1)]
    [InlineData(nameof(DataCleanupOptions.OutboxFailedRetentionDays), 0)]
    [InlineData(nameof(DataCleanupOptions.SoftDeleteRetentionDays), 0)]
    [InlineData(nameof(DataCleanupOptions.StalePaymentHours), 0)]
    public void IsValid_ValueOutOfRange_ReturnsFalse(string property, int value)
    {
        var options = new DataCleanupOptions();
        var info = typeof(DataCleanupOptions).GetProperty(property)!;
        info.SetValue(options, Convert.ChangeType(value, info.PropertyType));

        options.IsValid().Should().BeFalse();
    }
}
