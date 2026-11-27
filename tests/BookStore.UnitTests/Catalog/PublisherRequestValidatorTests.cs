using BookStore.Application.Catalog.Publishers;
using FluentAssertions;

namespace BookStore.UnitTests.Catalog;

public class PublisherRequestValidatorTests
{
    private readonly PublisherRequestValidator _validator = new();

    [Fact]
    public void Validate_ValidRequest_Passes() =>
        _validator.Validate(new PublisherRequest("NXB Trẻ")).IsValid.Should().BeTrue();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyName_Fails(string name) =>
        _validator.Validate(new PublisherRequest(name))
            .Errors.Should().Contain(e => e.PropertyName == "Name");

    [Fact]
    public void Validate_TooLongName_Fails() =>
        _validator.Validate(new PublisherRequest(new string('a', 151)))
            .Errors.Should().Contain(e => e.PropertyName == "Name");
}
