using BookStore.Application.Catalog.Authors;
using FluentAssertions;

namespace BookStore.UnitTests.Catalog;

public class AuthorRequestValidatorTests
{
    private readonly AuthorRequestValidator _validator = new();

    [Fact]
    public void Validate_ValidRequest_Passes()
    {
        _validator.Validate(new AuthorRequest("Nguyễn Nhật Ánh", "Nhà văn")).IsValid.Should().BeTrue();
        _validator.Validate(new AuthorRequest("Nguyễn Nhật Ánh", null)).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyName_Fails(string name) =>
        _validator.Validate(new AuthorRequest(name, null))
            .Errors.Should().Contain(e => e.PropertyName == "Name");

    [Fact]
    public void Validate_TooLongFields_Fail()
    {
        var result = _validator.Validate(new AuthorRequest(new string('a', 151), new string('b', 2001)));

        result.Errors.Select(e => e.PropertyName).Should().Contain(["Name", "Bio"]);
    }
}
