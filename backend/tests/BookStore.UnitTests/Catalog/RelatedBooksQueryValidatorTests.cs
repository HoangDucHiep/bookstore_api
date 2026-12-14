using BookStore.Application.Catalog.Books;
using FluentAssertions;

namespace BookStore.UnitTests.Catalog;

public class RelatedBooksQueryValidatorTests
{
    private readonly RelatedBooksQueryValidator _validator = new();

    [Fact]
    public void Validate_Defaults_Passes() =>
        _validator.Validate(new RelatedBooksQuery()).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    [InlineData(100)]
    public void Validate_LimitInBounds_Passes(int limit) =>
        _validator.Validate(new RelatedBooksQuery(limit)).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(101)]
    public void Validate_LimitOutOfBounds_Fails(int limit) =>
        _validator.Validate(new RelatedBooksQuery(limit))
            .Errors.Should().Contain(e => e.PropertyName == nameof(RelatedBooksQuery.Limit));
}
