using BookStore.Application.Reviews;
using FluentAssertions;

namespace BookStore.UnitTests.Reviews;

public class SetReviewVisibilityRequestValidatorTests
{
    private readonly SetReviewVisibilityRequestValidator _validator = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IsHidden_WhenProvided_IsValid(bool isHidden) =>
        _validator.Validate(new SetReviewVisibilityRequest(isHidden)).IsValid.Should().BeTrue();

    [Fact]
    public void IsHidden_WhenNull_IsInvalid()
    {
        var result = _validator.Validate(new SetReviewVisibilityRequest(null));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(SetReviewVisibilityRequest.IsHidden));
    }
}
