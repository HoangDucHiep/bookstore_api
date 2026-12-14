using BookStore.Application.Catalog.Categories;
using FluentAssertions;

namespace BookStore.UnitTests.Catalog;

public class CategoryRequestValidatorTests
{
    private readonly CategoryRequestValidator _validator = new();

    [Fact]
    public void Validate_ValidRequestWithAndWithoutSlug_Passes()
    {
        _validator.Validate(new CategoryRequest("Văn học", "van-hoc", null)).IsValid.Should().BeTrue();
        _validator.Validate(new CategoryRequest("Văn học", null, null)).IsValid.Should().BeTrue();
        _validator.Validate(new CategoryRequest("Văn học", "Van-Hoc", Guid.NewGuid())).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyName_Fails(string name) =>
        _validator.Validate(new CategoryRequest(name, "van-hoc", null))
            .Errors.Should().Contain(e => e.PropertyName == "Name");

    [Fact]
    public void Validate_TooLongNameOrSlug_Fails()
    {
        var result = _validator.Validate(new CategoryRequest(new string('a', 101), new string('b', 121), null));

        result.Errors.Select(e => e.PropertyName).Should().Contain(["Name", "Slug"]);
    }

    [Theory]
    [InlineData("van hoc")]
    [InlineData("van_hoc")]
    [InlineData("-van-hoc")]
    [InlineData("van-hoc-")]
    [InlineData("van--hoc")]
    [InlineData("văn-học")]
    public void Validate_InvalidSlugFormat_Fails(string slug) =>
        _validator.Validate(new CategoryRequest("Văn học", slug, null))
            .Errors.Should().Contain(e => e.PropertyName == "Slug");

    [Fact]
    public void Validate_SymbolsOnlyNameWithoutSlug_Fails() =>
        _validator.Validate(new CategoryRequest("!!!", null, null)).IsValid.Should().BeFalse();
}
