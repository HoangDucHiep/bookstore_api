using BookStore.Application.Catalog.Books;
using FluentAssertions;

namespace BookStore.UnitTests.Catalog;

public class BookListQueryValidatorTests
{
    private readonly BookListQueryValidator _validator = new();

    [Fact]
    public void Validate_Defaults_Passes() =>
        _validator.Validate(new BookListQuery()).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 20)]
    [InlineData(5, 100)]
    public void Validate_PagingInBounds_Passes(int page, int pageSize) =>
        _validator.Validate(new BookListQuery(Page: page, PageSize: pageSize)).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void Validate_PagingOutOfBounds_Fails(int page, int pageSize) =>
        _validator.Validate(new BookListQuery(Page: page, PageSize: pageSize)).IsValid.Should().BeFalse();

    [Fact]
    public void Validate_SearchTooLong_Fails() =>
        _validator.Validate(new BookListQuery(Search: new string('a', 101)))
            .Errors.Should().Contain(e => e.PropertyName == nameof(BookListQuery.Search));

    [Fact]
    public void Validate_EmptyFilterGuids_Fail()
    {
        _validator.Validate(new BookListQuery(CategoryId: Guid.Empty))
            .Errors.Should().Contain(e => e.PropertyName == nameof(BookListQuery.CategoryId));
        _validator.Validate(new BookListQuery(AuthorId: Guid.Empty))
            .Errors.Should().Contain(e => e.PropertyName == nameof(BookListQuery.AuthorId));
        _validator.Validate(new BookListQuery(PublisherId: Guid.Empty))
            .Errors.Should().Contain(e => e.PropertyName == nameof(BookListQuery.PublisherId));
    }

    [Theory]
    [InlineData(-1d, null)]
    [InlineData(null, -1d)]
    public void Validate_NegativePrice_Fails(double? minPrice, double? maxPrice) =>
        _validator.Validate(new BookListQuery(MinPrice: (decimal?)minPrice, MaxPrice: (decimal?)maxPrice))
            .IsValid.Should().BeFalse();

    [Fact]
    public void Validate_MinPriceGreaterThanMaxPrice_Fails() =>
        _validator.Validate(new BookListQuery(MinPrice: 100_000m, MaxPrice: 50_000m))
            .Errors.Should().Contain(e => e.PropertyName == nameof(BookListQuery.MinPrice));

    [Fact]
    public void Validate_MinPriceEqualToMaxPrice_Passes() =>
        _validator.Validate(new BookListQuery(MinPrice: 50_000m, MaxPrice: 50_000m))
            .IsValid.Should().BeTrue();

    [Theory]
    [InlineData(-0.1)]
    [InlineData(5.1)]
    public void Validate_MinRatingOutOfRange_Fails(double minRating) =>
        _validator.Validate(new BookListQuery(MinRating: (decimal)minRating))
            .Errors.Should().Contain(e => e.PropertyName == nameof(BookListQuery.MinRating));

    [Theory]
    [InlineData(0)]
    [InlineData(3.5)]
    [InlineData(5)]
    public void Validate_MinRatingInRange_Passes(double minRating) =>
        _validator.Validate(new BookListQuery(MinRating: (decimal)minRating))
            .IsValid.Should().BeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("newest")]
    [InlineData("PRICE_ASC")]
    [InlineData(" price_desc ")]
    [InlineData("bestselling")]
    [InlineData("rating")]
    public void Validate_ValidSortBy_Passes(string? sortBy) =>
        _validator.Validate(new BookListQuery(SortBy: sortBy)).IsValid.Should().BeTrue();

    [Theory]
    [InlineData("title")]
    [InlineData("price")]
    [InlineData("popular")]
    public void Validate_InvalidSortBy_Fails(string sortBy) =>
        _validator.Validate(new BookListQuery(SortBy: sortBy))
            .Errors.Should().Contain(e => e.PropertyName == nameof(BookListQuery.SortBy));
}
