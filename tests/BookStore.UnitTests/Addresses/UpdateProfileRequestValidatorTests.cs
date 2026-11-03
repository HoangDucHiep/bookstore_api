using BookStore.Application.Profile;
using FluentAssertions;

namespace BookStore.UnitTests.Addresses;

public class UpdateProfileRequestValidatorTests
{
    private readonly UpdateProfileRequestValidator _validator = new();

    [Theory]
    [InlineData("0901234567")]
    [InlineData(null)]
    [InlineData("")]
    public void Validate_PhoneOptionalButValidWhenGiven_Passes(string? phone) =>
        _validator.Validate(new UpdateProfileRequest("Nguyễn An", phone)).IsValid.Should().BeTrue();

    [Fact]
    public void Validate_BadPhone_Fails() =>
        _validator.Validate(new UpdateProfileRequest("Nguyễn An", "12345")).Errors
            .Should().Contain(e => e.PropertyName == "Phone");

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_BlankName_Fails(string name) =>
        _validator.Validate(new UpdateProfileRequest(name, null)).Errors
            .Should().Contain(e => e.PropertyName == "FullName");

    [Fact]
    public void Validate_NameTooLong_Fails() =>
        _validator.Validate(new UpdateProfileRequest(new string('a', 101), null)).IsValid.Should().BeFalse();
}
