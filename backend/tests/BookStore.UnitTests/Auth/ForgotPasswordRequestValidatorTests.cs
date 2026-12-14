using BookStore.Application.Auth;
using FluentAssertions;

namespace BookStore.UnitTests.Auth;

public class ForgotPasswordRequestValidatorTests
{
    private readonly ForgotPasswordRequestValidator _validator = new();

    [Fact]
    public void Validate_ValidEmail_Passes() =>
        _validator.Validate(new ForgotPasswordRequest("an@example.com")).IsValid.Should().BeTrue();

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public void Validate_InvalidEmail_Fails(string email) =>
        _validator.Validate(new ForgotPasswordRequest(email)).Errors
            .Should().Contain(e => e.PropertyName == "Email");
}
