using BookStore.Application.Reviews;
using BookStore.Domain.Reviews;
using FluentAssertions;

namespace BookStore.UnitTests.Reviews;

public class SetReviewVisibilityRequestValidatorTests
{
    private readonly SetReviewVisibilityRequestValidator _validator = new();

    [Theory]
    [InlineData(ReviewStatus.Visible)]
    [InlineData(ReviewStatus.Hidden)]
    public void Status_WhenProvided_IsValid(ReviewStatus status) =>
        _validator.Validate(new SetReviewVisibilityRequest(status)).IsValid.Should().BeTrue();

    [Fact]
    public void Status_WhenNull_IsInvalid()
    {
        var result = _validator.Validate(new SetReviewVisibilityRequest(null));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(SetReviewVisibilityRequest.Status));
    }

    [Fact]
    public void Status_Undefined_IsInvalid() =>
        _validator.Validate(new SetReviewVisibilityRequest((ReviewStatus)99)).IsValid.Should().BeFalse();
}
