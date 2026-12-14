using BookStore.Application.Orders;
using BookStore.Domain.Orders;
using FluentAssertions;

namespace BookStore.UnitTests.Orders;

public class OrderListQueryValidatorTests
{
    private readonly OrderListQueryValidator _validator = new();

    [Fact]
    public void Validate_Defaults_Passes() =>
        _validator.Validate(new OrderListQuery()).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 20)]
    [InlineData(5, 100)]
    public void Validate_PagingInBounds_Passes(int page, int pageSize) =>
        _validator.Validate(new OrderListQuery(page, pageSize)).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void Validate_PagingOutOfBounds_Fails(int page, int pageSize) =>
        _validator.Validate(new OrderListQuery(page, pageSize)).IsValid.Should().BeFalse();

    [Theory]
    [InlineData(OrderStatus.Pending)]
    [InlineData(OrderStatus.Processing)]
    [InlineData(OrderStatus.Shipping)]
    [InlineData(OrderStatus.Completed)]
    [InlineData(OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Expired)]
    public void Validate_ValidStatus_Passes(OrderStatus status) =>
        _validator.Validate(new OrderListQuery(Status: status)).IsValid.Should().BeTrue();

    [Fact]
    public void Validate_InvalidStatusEnumValue_Fails() =>
        _validator.Validate(new OrderListQuery(Status: (OrderStatus)999))
            .Errors.Should().Contain(e => e.PropertyName == nameof(OrderListQuery.Status));
}
