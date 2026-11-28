using BookStore.Application.Wishlist;
using FluentAssertions;

namespace BookStore.UnitTests.Wishlist;

public class WishlistValidatorTests
{
    [Fact]
    public void AddItem_EmptyBookId_Fails() =>
        new AddWishlistItemRequestValidator().Validate(new AddWishlistItemRequest(Guid.Empty)).IsValid.Should().BeFalse();

    [Fact]
    public void AddItem_ValidBookId_Passes() =>
        new AddWishlistItemRequestValidator().Validate(new AddWishlistItemRequest(Guid.NewGuid())).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(99, true)]
    [InlineData(100, false)]
    public void MoveToCart_Quantity_ValidatedLikeCart(int quantity, bool expected) =>
        new MoveToCartRequestValidator().Validate(new MoveToCartRequest(quantity)).IsValid.Should().Be(expected);

    [Fact]
    public void MoveToCart_DefaultQuantity_IsOne() => new MoveToCartRequest().Quantity.Should().Be(1);

    [Theory]
    [InlineData(0, 20, false)]
    [InlineData(1, 0, false)]
    [InlineData(1, 101, false)]
    [InlineData(1, 100, true)]
    public void ListQuery_Bounds(int page, int pageSize, bool expected) =>
        new WishlistListQueryValidator().Validate(new WishlistListQuery(page, pageSize)).IsValid.Should().Be(expected);
}
