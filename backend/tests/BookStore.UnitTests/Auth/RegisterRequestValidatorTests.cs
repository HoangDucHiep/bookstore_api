using BookStore.Application.Auth;
using FluentAssertions;

namespace BookStore.UnitTests.Auth;

public class RegisterRequestValidatorTests
{
    private readonly RegisterRequestValidator _validator = new();

    private static RegisterRequest Valid() => new("an@example.com", "Abcdef12", "Nguyễn An");

    [Fact]
    public void Validate_ValidRequest_Passes() =>
        _validator.Validate(Valid()).IsValid.Should().BeTrue();

    [Theory]
    [InlineData("short1A")]
    [InlineData("alllowercase1")]
    [InlineData("ALLUPPERCASE1")]
    [InlineData("NoDigitsHere")]
    [InlineData("")]
    public void Validate_WeakPassword_Fails(string password) =>
        _validator.Validate(Valid() with { Password = password }).Errors
            .Should().Contain(e => e.PropertyName == "Password");

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public void Validate_BadEmail_Fails(string email) =>
        _validator.Validate(Valid() with { Email = email }).Errors
            .Should().Contain(e => e.PropertyName == "Email");

    [Fact]
    public void Validate_BlankFullName_Fails() =>
        _validator.Validate(Valid() with { FullName = "  " }).Errors
            .Should().Contain(e => e.PropertyName == "FullName");
}
