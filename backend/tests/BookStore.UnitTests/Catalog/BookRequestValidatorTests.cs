using BookStore.Application.Catalog.Books;
using FluentAssertions;

namespace BookStore.UnitTests.Catalog;

public class BookRequestValidatorTests
{
    private readonly BookRequestValidator _validator = new();

    private static BookRequest Valid(
        string title = "Dế Mèn", string? slug = null, string? isbn = "978-604-1-00000-0",
        decimal price = 100_000, decimal? discount = null, int stock = 3, Guid[]? authors = null) =>
        new(title, slug, isbn, "Mô tả", price, discount, stock, 2020, 200,
            Guid.NewGuid(), Guid.NewGuid(), authors ?? [Guid.NewGuid()]);

    [Fact]
    public void Validate_ValidRequest_Passes() =>
        _validator.Validate(Valid(discount: 80_000)).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(100_000)]
    [InlineData(120_000)]
    public void Validate_DiscountPriceNotBelowPrice_Fails(decimal discount) =>
        _validator.Validate(Valid(price: 100_000, discount: discount))
            .Errors.Should().Contain(e => e.PropertyName == "DiscountPrice");

    [Fact]
    public void Validate_NegativeDiscountPrice_Fails() =>
        _validator.Validate(Valid(discount: -1)).Errors.Should().Contain(e => e.PropertyName == "DiscountPrice");

    [Fact]
    public void Validate_ZeroDiscountPrice_Passes() =>
        _validator.Validate(Valid(discount: 0)).IsValid.Should().BeTrue();

    [Fact]
    public void Validate_NegativePriceOrStock_Fails()
    {
        _validator.Validate(Valid(price: -1)).Errors.Should().Contain(e => e.PropertyName == "Price");
        _validator.Validate(Valid(stock: -1)).Errors.Should().Contain(e => e.PropertyName == "Stock");
    }

    [Fact]
    public void Validate_FractionalPrice_Fails() =>
        _validator.Validate(Valid(price: 100_000.5m)).Errors.Should().Contain(e => e.PropertyName == "Price");

    [Fact]
    public void Validate_EmptyTitle_Fails() =>
        _validator.Validate(Valid(title: " ")).Errors.Should().Contain(e => e.PropertyName == "Title");

    [Theory]
    [InlineData("123")]
    [InlineData("abcdefghij")]
    [InlineData("97860400000012")]
    public void Validate_InvalidIsbn_Fails(string isbn) =>
        _validator.Validate(Valid(isbn: isbn)).Errors.Should().Contain(e => e.PropertyName == "Isbn");

    [Theory]
    [InlineData("0-306-40615-2")]
    [InlineData("080442957X")]
    [InlineData("9786041000000")]
    [InlineData(null)]
    public void Validate_ValidIsbn_Passes(string? isbn) =>
        _validator.Validate(Valid(isbn: isbn)).IsValid.Should().BeTrue();

    [Fact]
    public void Validate_NoAuthors_Fails() =>
        _validator.Validate(Valid(authors: [])).Errors.Should().Contain(e => e.PropertyName == "AuthorIds");

    [Fact]
    public void Validate_EmptyAuthorGuid_Fails() =>
        _validator.Validate(Valid(authors: [Guid.Empty])).IsValid.Should().BeFalse();

    [Fact]
    public void Validate_InvalidSlug_Fails() =>
        _validator.Validate(Valid(slug: "De Men")).Errors.Should().Contain(e => e.PropertyName == "Slug");
}
