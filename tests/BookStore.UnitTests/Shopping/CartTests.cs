using BookStore.Domain.Common;
using BookStore.Domain.Shopping;
using FluentAssertions;

namespace BookStore.UnitTests.Shopping;

public class CartTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_SetsUserAndTimestamps()
    {
        var userId = Guid.NewGuid();

        var cart = Cart.Create(userId, Now);

        cart.Id.Should().NotBeEmpty();
        cart.UserId.Should().Be(userId);
        cart.CreatedAt.Should().Be(Now);
        cart.UpdatedAt.Should().Be(Now);
        cart.Items.Should().BeEmpty();
    }

    [Fact]
    public void Create_EmptyUserId_ThrowsDomainException()
    {
        var act = () => Cart.Create(Guid.Empty, Now);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Touch_UpdatesTimestamp()
    {
        var cart = Cart.Create(Guid.NewGuid(), Now);
        var later = Now.AddMinutes(5);

        cart.Touch(later);

        cart.UpdatedAt.Should().Be(later);
        cart.CreatedAt.Should().Be(Now);
    }
}
