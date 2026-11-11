using BookStore.Application.Stats;
using FluentAssertions;

namespace BookStore.UnitTests.Stats;

public class RevenueStatsQueryValidatorTests
{
    private readonly RevenueStatsQueryValidator _validator = new();

    [Fact]
    public void Validate_MaxRange366Days_Passes() =>
        _validator.Validate(new RevenueStatsQuery(new DateOnly(2024, 1, 1), new DateOnly(2024, 12, 31))).IsValid.Should().BeTrue();

    [Fact]
    public void Validate_367Days_Fails() =>
        _validator.Validate(new RevenueStatsQuery(new DateOnly(2024, 1, 1), new DateOnly(2025, 1, 1))).IsValid.Should().BeFalse();

    [Fact]
    public void Validate_FromAfterTo_Fails() =>
        _validator.Validate(new RevenueStatsQuery(new DateOnly(2026, 2, 2), new DateOnly(2026, 2, 1))).IsValid.Should().BeFalse();

    [Fact]
    public void Validate_SameDay_Passes() =>
        _validator.Validate(new RevenueStatsQuery(new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 1))).IsValid.Should().BeTrue();

    [Fact]
    public void Validate_MissingDates_Fails() =>
        _validator.Validate(new RevenueStatsQuery()).Errors.Should().HaveCount(2);
}
