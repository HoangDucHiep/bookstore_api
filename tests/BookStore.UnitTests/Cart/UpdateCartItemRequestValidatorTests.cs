using BookStore.Application.Carts;
using FluentAssertions;

namespace BookStore.UnitTests.Carts;

public class UpdateCartItemRequestValidatorTests
{
    private readonly UpdateCartItemRequestValidator _validator = new();

    [Theory]
    [InlineData(1)]
    [InlineData(99)]
    public void Validate_QuantityAtBounds_Passes(int quantity) =>
        _validator.Validate(new UpdateCartItemRequest(quantity)).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(100)]
    public void Validate_QuantityOutOfBounds_Fails(int quantity) =>
        _validator.Validate(new UpdateCartItemRequest(quantity)).Errors
            .Should().Contain(e => e.PropertyName == "Quantity");
}
