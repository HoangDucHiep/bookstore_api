using BookStore.Application.Carts;
using FluentAssertions;

namespace BookStore.UnitTests.Carts;

public class AddCartItemRequestValidatorTests
{
    private readonly AddCartItemRequestValidator _validator = new();

    [Fact]
    public void Validate_ValidRequest_Passes() =>
        _validator.Validate(new AddCartItemRequest(Guid.NewGuid(), 1)).IsValid.Should().BeTrue();

    [Fact]
    public void Validate_EmptyBookId_Fails() =>
        _validator.Validate(new AddCartItemRequest(Guid.Empty, 1)).Errors
            .Should().Contain(e => e.PropertyName == "BookId");

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(100)]
    public void Validate_QuantityOutOfBounds_Fails(int quantity) =>
        _validator.Validate(new AddCartItemRequest(Guid.NewGuid(), quantity)).Errors
            .Should().Contain(e => e.PropertyName == "Quantity");

    [Theory]
    [InlineData(1)]
    [InlineData(99)]
    public void Validate_QuantityAtBounds_Passes(int quantity) =>
        _validator.Validate(new AddCartItemRequest(Guid.NewGuid(), quantity)).IsValid.Should().BeTrue();
}
