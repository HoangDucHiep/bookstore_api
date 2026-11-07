using BookStore.Domain.Common;
using BookStore.Domain.Shopping;
using FluentAssertions;

namespace BookStore.UnitTests.Shopping;

public class CartItemTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_ValidInputs_SetsFields()
    {
        var cartId = Guid.NewGuid();
        var bookId = Guid.NewGuid();

        var item = CartItem.Create(cartId, bookId, 3, Now);

        item.Id.Should().NotBeEmpty();
        item.CartId.Should().Be(cartId);
        item.BookId.Should().Be(bookId);
        item.Quantity.Should().Be(3);
        item.CreatedAt.Should().Be(Now);
        item.UpdatedAt.Should().Be(Now);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(100)]
    public void Create_QuantityOutOfBounds_ThrowsDomainException(int quantity)
    {
        var act = () => CartItem.Create(Guid.NewGuid(), Guid.NewGuid(), quantity, Now);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_EmptyIds_ThrowsDomainException()
    {
        ((Action)(() => CartItem.Create(Guid.Empty, Guid.NewGuid(), 1, Now))).Should().Throw<DomainException>();
        ((Action)(() => CartItem.Create(Guid.NewGuid(), Guid.Empty, 1, Now))).Should().Throw<DomainException>();
    }

    [Fact]
    public void SetQuantity_Valid_UpdatesQuantityAndTimestamp()
    {
        var item = CartItem.Create(Guid.NewGuid(), Guid.NewGuid(), 2, Now);
        var later = Now.AddMinutes(2);

        item.SetQuantity(5, later);

        item.Quantity.Should().Be(5);
        item.UpdatedAt.Should().Be(later);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    [InlineData(100)]
    public void SetQuantity_OutOfBounds_ThrowsDomainException(int quantity)
    {
        var item = CartItem.Create(Guid.NewGuid(), Guid.NewGuid(), 2, Now);

        var act = () => item.SetQuantity(quantity, Now);

        act.Should().Throw<DomainException>();
    }
}
