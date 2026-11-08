using BookStore.Domain.Common;
using BookStore.Domain.Orders;
using FluentAssertions;

namespace BookStore.UnitTests.Orders;

public class OrderTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 3, 0, 0, DateTimeKind.Utc);
    private static readonly ShippingAddressSnapshot Address =
        new("Nguyễn An", "0901234567", "Hà Nội", "Cầu Giấy", "Dịch Vọng", "1 Xuân Thủy");

    private static OrderLine Line(decimal price = 100_000m, int quantity = 2) =>
        new(Guid.NewGuid(), "Dế Mèn", price, quantity);

    private static Order Place(
        IReadOnlyCollection<OrderLine>? lines = null, decimal discount = 0m, decimal shipping = 30_000m,
        Guid? couponId = null, string? couponCode = null, string? note = null) =>
        Order.PlaceCod(Guid.NewGuid(), lines ?? [Line()], discount, shipping, couponId, couponCode, Address, note, Now);

    [Fact]
    public void PlaceCod_ValidInput_IsProcessingAndUnpaidWithServerTotals()
    {
        var order = Place([Line(100_000m, 2), Line(50_000m, 1)], shipping: 30_000m);

        order.Status.Should().Be(OrderStatus.Processing);
        order.PaymentMethod.Should().Be(PaymentMethod.COD);
        order.PaymentStatus.Should().Be(PaymentStatus.Unpaid);
        order.Subtotal.Should().Be(250_000m);
        order.Total.Should().Be(280_000m);
        order.Items.Should().HaveCount(2);
        order.Items.Sum(i => i.LineTotal).Should().Be(order.Subtotal);
        order.CreatedAt.Should().Be(Now);
        order.ExpiresAt.Should().BeNull();
    }

    [Fact]
    public void PlaceCod_WithCoupon_TotalSubtractsDiscountAndAddsShipping()
    {
        var order = Place([Line(100_000m, 3)], discount: 30_000m, shipping: 0m, couponId: Guid.NewGuid(), couponCode: "SALE10");

        order.Total.Should().Be(270_000m);
        order.CouponCode.Should().Be("SALE10");
    }

    [Fact]
    public void AssignOrderNumber_WorksOnceOnly()
    {
        var order = Place();
        order.OrderNumber.Should().BeEmpty();

        order.AssignOrderNumber("BK20261128-0001");

        order.OrderNumber.Should().Be("BK20261128-0001");
        FluentActions.Invoking(() => order.AssignOrderNumber("BK20261128-0002")).Should().Throw<DomainException>();
        FluentActions.Invoking(() => Place().AssignOrderNumber(" ")).Should().Throw<DomainException>();
    }

    [Fact]
    public void PlaceCod_CopiesAddressSnapshot()
    {
        var order = Place();

        order.ReceiverName.Should().Be("Nguyễn An");
        order.ReceiverPhone.Should().Be("0901234567");
        (order.Province, order.District, order.Ward, order.Street)
            .Should().Be(("Hà Nội", "Cầu Giấy", "Dịch Vọng", "1 Xuân Thủy"));
    }

    [Fact]
    public void PlaceCod_BlankNote_IsStoredAsNull() =>
        Place(note: "   ").Note.Should().BeNull();

    [Fact]
    public void PlaceCod_NoLines_Throws() =>
        FluentActions.Invoking(() => Place(lines: [])).Should().Throw<DomainException>();

    [Fact]
    public void PlaceCod_DuplicateBook_Throws()
    {
        var line = Line();

        FluentActions.Invoking(() => Place(lines: [line, line])).Should().Throw<DomainException>();
    }

    [Fact]
    public void PlaceCod_DiscountAboveSubtotal_Throws() =>
        FluentActions.Invoking(() => Place([Line(10_000m, 1)], discount: 10_001m, couponId: Guid.NewGuid(), couponCode: "X"))
            .Should().Throw<DomainException>();

    [Fact]
    public void PlaceCod_DiscountWithoutCoupon_Throws() =>
        FluentActions.Invoking(() => Place(discount: 1_000m)).Should().Throw<DomainException>();

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    public void PlaceCod_NegativeMoney_Throws(int discount, int shipping) =>
        FluentActions.Invoking(() => Place(discount: discount, shipping: shipping, couponId: Guid.NewGuid(), couponCode: "X"))
            .Should().Throw<DomainException>();

    [Fact]
    public void PlaceCod_FractionalShipping_Throws() =>
        FluentActions.Invoking(() => Place(shipping: 100.5m)).Should().Throw<DomainException>();

    [Fact]
    public void PlaceCod_NoteTooLong_Throws() =>
        FluentActions.Invoking(() => Place(note: new string('a', Order.NoteMaxLength + 1))).Should().Throw<DomainException>();

    [Fact]
    public void OrderItem_Create_InvalidValues_Throw()
    {
        FluentActions.Invoking(() => OrderItem.Create(Guid.NewGuid(), Guid.NewGuid(), "A", 100m, 0)).Should().Throw<DomainException>();
        FluentActions.Invoking(() => OrderItem.Create(Guid.NewGuid(), Guid.NewGuid(), " ", 100m, 1)).Should().Throw<DomainException>();
        FluentActions.Invoking(() => OrderItem.Create(Guid.NewGuid(), Guid.NewGuid(), "A", -1m, 1)).Should().Throw<DomainException>();
    }
}
