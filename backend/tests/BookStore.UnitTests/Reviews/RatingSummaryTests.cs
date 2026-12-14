using BookStore.Application.Reviews;
using FluentAssertions;

namespace BookStore.UnitTests.Reviews;

public class RatingSummaryTests
{
    private static RatingSummary From(params (int Rating, int Count)[] counts) =>
        RatingSummary.FromDistribution(counts.Select(c => KeyValuePair.Create(c.Rating, c.Count)));

    [Fact]
    public void FromDistribution_NoReviews_IsZeroWithAllFiveBuckets()
    {
        var summary = From();

        summary.AverageRating.Should().Be(0m);
        summary.ReviewCount.Should().Be(0);
        summary.Distribution.Keys.Should().Equal(1, 2, 3, 4, 5);
        summary.Distribution.Values.Should().OnlyContain(v => v == 0);
    }

    [Fact]
    public void FromDistribution_Mixed_ComputesCountAndAverage()
    {
        var summary = From((5, 1), (4, 2)); // (5 + 4 + 4) / 3 = 4.333...

        summary.ReviewCount.Should().Be(3);
        summary.AverageRating.Should().Be(4.33m);
        summary.Distribution.Values.Sum().Should().Be(summary.ReviewCount);
    }

    [Theory]
    [InlineData(5, 4, 5, 4.67)] // 14 / 3 = 4.6667 làm tròn lên
    [InlineData(1, 1, 1, 1.0)]
    public void FromDistribution_RoundsToTwoDecimals(int a, int b, int c, double expected) =>
        From((a, 1), (b, 1), (c, 1)).AverageRating.Should().Be((decimal)expected);

    [Fact]
    public void FromDistribution_MidpointRoundsAwayFromZero()
    {
        // 33 / 8 = 4.125 đúng một nửa: phải ra 4.13 (xa số 0), không phải 4.12 (làm tròn chẵn).
        var midpoint = From((5, 1), (4, 7));
        midpoint.ReviewCount.Should().Be(8);
        midpoint.AverageRating.Should().Be(4.13m);
    }

    [Fact]
    public void FromDistribution_RepeatedRatingKeys_AreSummed() =>
        From((3, 1), (3, 2)).Distribution[3].Should().Be(3);

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void FromDistribution_RatingOutsideRange_Throws(int rating)
    {
        var act = () => From((rating, 1));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
