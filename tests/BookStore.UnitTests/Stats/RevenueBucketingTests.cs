using System.Globalization;
using BookStore.Application.Stats;
using FluentAssertions;

namespace BookStore.UnitTests.Stats;

public class RevenueBucketingTests
{
    [Fact]
    public void StartOfDayUtc_IsSevenHoursBeforeUtcMidnight() =>
        VietnamTime.StartOfDayUtc(new DateOnly(2026, 2, 1))
            .Should().Be(new DateTime(2026, 1, 31, 17, 0, 0, DateTimeKind.Utc));

    [Theory]
    [InlineData("2026-01-31T16:59:59Z", "2026-01-31")]
    [InlineData("2026-01-31T17:00:00Z", "2026-02-01")]
    [InlineData("2026-01-31T18:00:00Z", "2026-02-01")]
    [InlineData("2026-02-01T16:59:59Z", "2026-02-01")]
    public void ToLocalDate_RollsOverAtMidnightVietnam(string utc, string expected) =>
        VietnamTime.ToLocalDate(DateTime.Parse(utc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal))
            .Should().Be(DateOnly.Parse(expected, CultureInfo.InvariantCulture));

    [Fact]
    public void Enumerate_Day_IncludesBothEnds() =>
        RevenueBuckets.Enumerate(new DateOnly(2026, 2, 27), new DateOnly(2026, 3, 2), RevenueGrouping.Day)
            .Should().Equal(new DateOnly(2026, 2, 27), new DateOnly(2026, 2, 28), new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 2));

    [Fact]
    public void Enumerate_Month_StartsAtFirstOfMonthAndCoversPartialMonths() =>
        RevenueBuckets.Enumerate(new DateOnly(2025, 12, 15), new DateOnly(2026, 2, 3), RevenueGrouping.Month)
            .Should().Equal(new DateOnly(2025, 12, 1), new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1));

    [Fact]
    public void ZeroFill_FillsMissingBucketsWithZero()
    {
        var found = new Dictionary<DateOnly, (decimal Revenue, int OrderCount)> { [new DateOnly(2026, 2, 2)] = (150_000m, 2) };

        var points = RevenueBuckets.ZeroFill(new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 3), RevenueGrouping.Day, found);

        points.Should().Equal(
            new RevenuePointResponse(new DateOnly(2026, 2, 1), 0, 0),
            new RevenuePointResponse(new DateOnly(2026, 2, 2), 150_000m, 2),
            new RevenuePointResponse(new DateOnly(2026, 2, 3), 0, 0));
    }
}
