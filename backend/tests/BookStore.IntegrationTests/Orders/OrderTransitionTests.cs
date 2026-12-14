using System.Net;
using BookStore.Domain.Orders;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Orders;

[Collection(PostgresCollection.Name)]
public class OrderTransitionTests(PostgresFixture postgres) : OrderTransitionTestBase(postgres)
{
    [Fact]
    public async Task Ship_ThenComplete_IncrementsSoldCountOnceAndCodBecomesPaid()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 3);

        var shipping = await ReadOkOrderAsync(await ShipAsync(admin, order.Id));
        shipping.Status.Should().Be(OrderStatus.Shipping);
        (await SoldCountOfAsync(book.Id)).Should().Be(0);

        var completed = await ReadOkOrderAsync(await CompleteAsync(admin, order.Id));

        completed.Status.Should().Be(OrderStatus.Completed);
        completed.PaymentStatus.Should().Be(PaymentStatus.Paid);
        (await SoldCountOfAsync(book.Id)).Should().Be(3);
        (await StockOfAsync(book.Id)).Should().Be(7);
        (await OrderInDbAsync(order.Id)).PaidAt.Should().BeCloseTo(Clock.UtcNow, TimeSpan.FromMilliseconds(1));

        // Gọi lần hai bị từ chối và không nhân đôi SoldCount.
        (await CompleteAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await SoldCountOfAsync(book.Id)).Should().Be(3);
    }

    [Fact]
    public async Task Complete_BookSoftDeletedAfterOrder_StillCountsSold()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 2);
        (await ShipAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await SendAsync(HttpMethod.Delete, $"/api/v1/admin/books/{book.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await CompleteAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await SoldCountOfAsync(book.Id)).Should().Be(2);
    }

    [Fact]
    public async Task Admin_CannotSkipStatesOrGoBackwards()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 1);

        // Processing -> Completed bị cấm.
        (await CompleteAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await OrderInDbAsync(order.Id)).Status.Should().Be(OrderStatus.Processing);

        (await ShipAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);
        // Shipping -> Shipping bị cấm.
        (await ShipAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        (await CompleteAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);
        // Completed -> Shipping bị cấm.
        (await ShipAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await OrderInDbAsync(order.Id)).Status.Should().Be(OrderStatus.Completed);
        (await SoldCountOfAsync(book.Id)).Should().Be(1);
    }

    [Fact]
    public async Task Admin_CannotShipOrCompleteCancelledOrder()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 1);
        (await CancelAsync(customer.Token, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await ShipAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await CompleteAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        (await OrderInDbAsync(order.Id)).Status.Should().Be(OrderStatus.Cancelled);
        (await SoldCountOfAsync(book.Id)).Should().Be(0);
    }

    [Fact]
    public async Task Transitions_UnknownOrder_Returns404()
    {
        var admin = await LoginAsAdminAsync();

        (await ShipAsync(admin, Guid.NewGuid())).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await CompleteAsync(admin, Guid.NewGuid())).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await AdminCancelAsync(admin, Guid.NewGuid())).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("Pending", null)]
    [InlineData("Processing", null)]
    [InlineData("Expired", null)]
    [InlineData("NotAStatus", null)]
    [InlineData("Shipping", "lý do chỉ dành cho hủy")]
    public async Task UpdateStatus_InvalidRequest_Returns400AndLeavesOrderUnchanged(string status, string? reason)
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 1);

        (await UpdateStatusAsync(admin, order.Id, status, reason)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await OrderInDbAsync(order.Id)).Status.Should().Be(OrderStatus.Processing);
    }

    [Theory]
    [InlineData("ship")]
    [InlineData("complete")]
    [InlineData("cancel")]
    public async Task OldPostTransitionRoutes_AreGone(string action)
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 1);

        var response = await SendAsync(HttpMethod.Post, $"/api/v1/admin/orders/{order.Id}/{action}", admin);

        response.IsSuccessStatusCode.Should().BeFalse();
        (await OrderInDbAsync(order.Id)).Status.Should().Be(OrderStatus.Processing);
    }

    [Fact]
    public async Task Transitions_CustomerToken_Returns403_AndAnonymousReturns401()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 1);

        (await ShipAsync(customer.Token, order.Id)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await CompleteAsync(customer.Token, order.Id)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ShipAsync(null!, order.Id)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        (await OrderInDbAsync(order.Id)).Status.Should().Be(OrderStatus.Processing);
    }

    [Fact]
    public async Task Complete_InvalidatesBookCache_ShipAndRejectedCompleteDoNot()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 1);
        var before = Spy.BooksInvalidations;

        (await CompleteAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ShipAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);
        Spy.BooksInvalidations.Should().Be(before);

        (await CompleteAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);
        Spy.BooksInvalidations.Should().Be(before + 1);
    }

    [Fact]
    public async Task Complete_ParallelDoubleComplete_IncrementsSoldCountExactlyOnce()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 2);
        (await ShipAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => CompleteAsync(admin, order.Id)));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity).Should().Be(3);
        (await SoldCountOfAsync(book.Id)).Should().Be(2);
    }
}
