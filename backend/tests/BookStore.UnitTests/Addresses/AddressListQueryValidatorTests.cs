using BookStore.Application.Addresses;
using FluentAssertions;

namespace BookStore.UnitTests.Addresses;

public class AddressListQueryValidatorTests
{
    private readonly AddressListQueryValidator _validator = new();

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 20)]
    [InlineData(5, 100)]
    public void Validate_InBounds_Passes(int page, int pageSize) =>
        _validator.Validate(new AddressListQuery(page, pageSize)).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void Validate_OutOfBounds_Fails(int page, int pageSize) =>
        _validator.Validate(new AddressListQuery(page, pageSize)).IsValid.Should().BeFalse();
}
