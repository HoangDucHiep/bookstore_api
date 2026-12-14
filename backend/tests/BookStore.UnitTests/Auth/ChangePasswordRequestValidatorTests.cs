using BookStore.Application.Auth;
using FluentAssertions;

namespace BookStore.UnitTests.Auth;

public class ChangePasswordRequestValidatorTests
{
    private readonly ChangePasswordRequestValidator _validator = new();

    private static ChangePasswordRequest Valid() => new("OldPass12", "NewPass12");

    [Fact]
    public void Validate_ValidRequest_Passes() =>
        _validator.Validate(Valid()).IsValid.Should().BeTrue();

    [Fact]
    public void Validate_EmptyCurrentPassword_Fails() =>
        _validator.Validate(Valid() with { CurrentPassword = "" }).Errors
            .Should().Contain(e => e.PropertyName == "CurrentPassword");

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
