using BookStore.Application.Auth;
using FluentAssertions;

namespace BookStore.UnitTests.Auth;

public class ResetPasswordRequestValidatorTests
{
    private readonly ResetPasswordRequestValidator _validator = new();

    private static ResetPasswordRequest Valid() => new("valid-token", "Abcdef12");

    [Fact]
    public void Validate_ValidRequest_Passes() =>
        _validator.Validate(Valid()).IsValid.Should().BeTrue();

    [Fact]
    public void Validate_EmptyToken_Fails() =>
        _validator.Validate(Valid() with { Token = "" }).Errors
            .Should().Contain(e => e.PropertyName == "Token");

    [Theory]
    [InlineData("short1A")]
    [InlineData("alllowercase1")]
    [InlineData("ALLUPPERCASE1")]
    [InlineData("NoDigitsHere")]
    [InlineData("")]
    public void Validate_WeakNewPassword_Fails(string password) =>
        _validator.Validate(Valid() with { NewPassword = password }).Errors
            .Should().Contain(e => e.PropertyName == "NewPassword");
}
