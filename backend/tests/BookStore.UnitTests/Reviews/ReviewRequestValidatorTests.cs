using BookStore.Application.Reviews;
using FluentAssertions;

namespace BookStore.UnitTests.Reviews;

public class ReviewRequestValidatorTests
{
    private readonly ReviewRequestValidator _validator = new();
    private readonly ReviewListQueryValidator _queryValidator = new();

    [Theory]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(0, false)]
    [InlineData(6, false)]
    public void Rating_MustBeBetweenOneAndFive(int rating, bool valid) =>
        _validator.Validate(new ReviewRequest(rating, null, null)).IsValid.Should().Be(valid);

    [Fact]
    public void Content_ExactlyMax_IsValid_AndOneOverIsInvalid()
    {
        _validator.Validate(new ReviewRequest(4, null, new string('a', 2000))).IsValid.Should().BeTrue();
        _validator.Validate(new ReviewRequest(4, null, new string('a', 2001))).IsValid.Should().BeFalse();
    }

    [Fact]
    public void Title_ExactlyMax_IsValid_AndOneOverIsInvalid()
    {
        _validator.Validate(new ReviewRequest(4, new string('a', 200), null)).IsValid.Should().BeTrue();
        _validator.Validate(new ReviewRequest(4, new string('a', 201), null)).IsValid.Should().BeFalse();
    }

    [Fact]
    public void TextLength_IsMeasuredAfterTrim() =>
        _validator.Validate(new ReviewRequest(4, "  " + new string('b', 200) + "  ", "  " + new string('a', 2000) + "  "))
            .IsValid.Should().BeTrue();

    [Theory]
    [InlineData(1, 20, true)]
    [InlineData(1, 100, true)]
    [InlineData(1, 101, false)]
    [InlineData(1, 0, false)]
    [InlineData(0, 20, false)]
    public void ListQuery_PageAndPageSizeBounds(int page, int pageSize, bool valid) =>
        _queryValidator.Validate(new ReviewListQuery(page, pageSize)).IsValid.Should().Be(valid);

    [Theory]
    [InlineData(null, true)]
    [InlineData("newest", true)]
    [InlineData("rating", true)]
    [InlineData("RATING", true)]
    [InlineData("oldest", false)]
    [InlineData("", false)]
    public void ListQuery_SortMustBeKnown(string? sort, bool valid) =>
        _queryValidator.Validate(new ReviewListQuery(1, 20, sort)).IsValid.Should().Be(valid);
}
