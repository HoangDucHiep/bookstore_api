using BookStore.Application.Catalog;
using FluentAssertions;

namespace BookStore.UnitTests.Catalog;

public class CatalogListQueryValidatorTests
{
    private readonly CatalogListQueryValidator _validator = new();

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 20)]
    [InlineData(5, 100)]
    public void Validate_InBounds_Passes(int page, int pageSize) =>
        _validator.Validate(new CatalogListQuery(page, pageSize)).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void Validate_OutOfBounds_Fails(int page, int pageSize) =>
        _validator.Validate(new CatalogListQuery(page, pageSize)).IsValid.Should().BeFalse();

    [Fact]
    public void Validate_SearchTooLong_Fails() =>
        _validator.Validate(new CatalogListQuery(1, 20, new string('a', 101)))
            .Errors.Should().Contain(e => e.PropertyName == "Search");
}
