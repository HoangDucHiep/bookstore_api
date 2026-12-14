using BookStore.Application.Orders;
using BookStore.Domain.Orders;
using FluentAssertions;

namespace BookStore.UnitTests.Orders;

public class AdminOrderListQueryValidatorTests
{
    private readonly AdminOrderListQueryValidator _validator = new();

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 20)]
    [InlineData(5, 100)]
    public void Validate_InBounds_Passes(int page, int pageSize) =>
        _validator.Validate(new AdminOrderListQuery(page, pageSize)).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void Validate_OutOfBounds_Fails(int page, int pageSize) =>
        _validator.Validate(new AdminOrderListQuery(page, pageSize)).IsValid.Should().BeFalse();

    [Fact]
    public void Validate_InvalidStatus_Fails() =>
        _validator.Validate(new AdminOrderListQuery(Status: (OrderStatus)999))
            .Errors.Should().Contain(e => e.PropertyName == nameof(AdminOrderListQuery.Status));

    [Fact]
    public void Validate_InvalidPaymentStatus_Fails() =>
        _validator.Validate(new AdminOrderListQuery(PaymentStatus: (PaymentStatus)999))
            .Errors.Should().Contain(e => e.PropertyName == nameof(AdminOrderListQuery.PaymentStatus));

    [Fact]
    public void Validate_OrderNumberTooLong_Fails() =>
        _validator.Validate(new AdminOrderListQuery(OrderNumber: new string('A', 33)))
            .Errors.Should().Contain(e => e.PropertyName == nameof(AdminOrderListQuery.OrderNumber));

    [Fact]
    public void Validate_ValidFilters_Passes() =>
        _validator.Validate(new AdminOrderListQuery(
            Page: 2,
            PageSize: 50,
            Status: OrderStatus.Processing,
            PaymentStatus: PaymentStatus.Unpaid,
            OrderNumber: "BK20261128-0001")).IsValid.Should().BeTrue();
}
