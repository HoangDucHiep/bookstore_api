using BookStore.Application.Catalog.Books;
using FluentAssertions;

namespace BookStore.UnitTests.Catalog;

public class FeaturedBooksQueryValidatorTests
{
    private readonly FeaturedBooksQueryValidator _validator = new();

    [Fact]
    public void Validate_Defaults_Passes() =>
        _validator.Validate(new FeaturedBooksQuery()).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 20)]
    [InlineData(3, 100)]
    public void Validate_PagingInBounds_Passes(int page, int pageSize) =>
        _validator.Validate(new FeaturedBooksQuery(page, pageSize)).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void Validate_PagingOutOfBounds_Fails(int page, int pageSize) =>
        _validator.Validate(new FeaturedBooksQuery(page, pageSize)).IsValid.Should().BeFalse();
}
