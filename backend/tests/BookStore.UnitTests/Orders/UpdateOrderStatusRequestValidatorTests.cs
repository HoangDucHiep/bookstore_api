using BookStore.Application.Orders;
using BookStore.Domain.Orders;
using FluentAssertions;

namespace BookStore.UnitTests.Orders;

public class UpdateOrderStatusRequestValidatorTests
{
    private readonly UpdateOrderStatusRequestValidator _validator = new();

    [Theory]
    [InlineData(OrderStatus.Shipping)]
    [InlineData(OrderStatus.Completed)]
    [InlineData(OrderStatus.Cancelled)]
    public void Validate_AdminTargetStatus_Passes(OrderStatus status) =>
        _validator.Validate(new UpdateOrderStatusRequest(status, null)).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(OrderStatus.Pending)]
    [InlineData(OrderStatus.Processing)]
    [InlineData(OrderStatus.Expired)]
    [InlineData((OrderStatus)999)]
    public void Validate_StatusAdminCannotSet_Fails(OrderStatus status) =>
        _validator.Validate(new UpdateOrderStatusRequest(status, null))
            .Errors.Should().Contain(e => e.PropertyName == nameof(UpdateOrderStatusRequest.Status));

    [Fact]
    public void Validate_MissingStatus_Fails() =>
        _validator.Validate(new UpdateOrderStatusRequest(null, null))
            .Errors.Should().Contain(e => e.PropertyName == nameof(UpdateOrderStatusRequest.Status));

    [Fact]
    public void Validate_CancelWithReason_Passes() =>
        _validator.Validate(new UpdateOrderStatusRequest(OrderStatus.Cancelled, "Khách đổi ý")).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(OrderStatus.Shipping)]
    [InlineData(OrderStatus.Completed)]
    public void Validate_ReasonWithoutCancel_Fails(OrderStatus status) =>
        _validator.Validate(new UpdateOrderStatusRequest(status, "lý do"))
            .Errors.Should().Contain(e => e.PropertyName == nameof(UpdateOrderStatusRequest.Reason));

    [Fact]
    public void Validate_ReasonTooLong_Fails() =>
        _validator.Validate(new UpdateOrderStatusRequest(OrderStatus.Cancelled, new string('x', Order.CancelReasonMaxLength + 1)))
            .Errors.Should().Contain(e => e.PropertyName == nameof(UpdateOrderStatusRequest.Reason));
}
