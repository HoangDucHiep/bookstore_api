using BookStore.Application.Addresses;
using FluentAssertions;

namespace BookStore.UnitTests.Addresses;

public class AddressRequestValidatorTests
{
    private readonly AddressRequestValidator _validator = new();

    private static AddressRequest Valid() =>
        new("Nguyễn An", "0901234567", "Hà Nội", "Cầu Giấy", "Dịch Vọng", "1 Xuân Thủy", false);

    [Fact]
    public void Validate_ValidRequest_Passes() => _validator.Validate(Valid()).IsValid.Should().BeTrue();

    [Theory]
    [InlineData("+84901234567")]
    [InlineData("0351234567")]
    public void Validate_ValidPhoneFormats_Pass(string phone) =>
        _validator.Validate(Valid() with { Phone = phone }).IsValid.Should().BeTrue();

    [Theory]
    [InlineData("")]
    [InlineData("123")]
    [InlineData("09012345678")]
    [InlineData("abc0901234")]
    [InlineData("84901234567")]
    [InlineData("0912345678\n")]
    public void Validate_BadPhone_Fails(string phone) =>
        _validator.Validate(Valid() with { Phone = phone }).Errors.Should().Contain(e => e.PropertyName == "Phone");

    [Fact]
    public void Validate_EmptyRequiredFields_FailsForEach()
    {
        var result = _validator.Validate(new AddressRequest("", "0901234567", "", "", "", "", false));

        result.Errors.Select(e => e.PropertyName)
            .Should().Contain(["ReceiverName", "Province", "District", "Ward", "Street"]);
    }

    [Fact]
    public void Validate_TooLongFields_Fail()
    {
        var result = _validator.Validate(Valid() with { ReceiverName = new string('a', 101), Street = new string('b', 201) });

        result.Errors.Select(e => e.PropertyName).Should().Contain(["ReceiverName", "Street"]);
    }
}
