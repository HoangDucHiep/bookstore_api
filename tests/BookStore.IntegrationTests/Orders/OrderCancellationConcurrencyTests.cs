using System.Net;
using BookStore.Domain.Orders;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Orders;

/// <summary>Chạy trên PostgreSQL thật: chỉ DB mới chứng minh khóa dòng Order và các UPDATE nguyên tử hoạt động.</summary>
[Collection(PostgresCollection.Name)]
public class OrderCancellationConcurrencyTests(PostgresFixture postgres) : OrderTransitionTestBase(postgres)
{
    [Fact]
    public async Task Cancel_ParallelDoubleCancel_RestoresStockAndCouponExactlyOnce()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var coupon = await CreateCouponAsync(admin);
        var customer = await NewCustomerAsync("a@example.com");
        var other = await NewCustomerAsync("b@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 3, "SALE10");
        await PlaceCodOrderAsync(other, book.Id, 1, "SALE10");

        var responses = await Task.WhenAll(
            CancelAsync(customer.Token, order.Id),
            CancelAsync(customer.Token, order.Id),
            AdminCancelAsync(admin, order.Id),
            CancelAsync(customer.Token, order.Id));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity).Should().Be(3);
        (await StockOfAsync(book.Id)).Should().Be(9); // 10 - 3 - 1 + 3, trả đúng một lần
        (await UsedCountOfAsync(coupon.Id)).Should().Be(1);
        (await CouponUsageCountAsync(order.Id)).Should().Be(0);
        (await Db.EmailOutbox.AsNoTracking().CountAsync(e => e.TemplateName == "order-cancelled")).Should().Be(1);
    }

    [Fact]
    public async Task CancelVersusShip_Parallel_ExactlyOneWinsAndStateIsConsistent()
    {
        // Lặp để cả hai thứ tự thắng đều có cơ hội xảy ra; mỗi vòng dùng một đơn mới.
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 100);
        var customer = await NewCustomerAsync("a@example.com");
        var expectedStock = 100;

        for (var round = 0; round < 8; round++)
        {
            var order = await PlaceCodOrderAsync(customer, book.Id, 2);
            expectedStock -= 2;

            var cancel = CancelAsync(customer.Token, order.Id);
            var ship = ShipAsync(admin, order.Id);
            var responses = await Task.WhenAll(cancel, ship);

            responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1);
            responses.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity).Should().Be(1);

            var final = (await OrderInDbAsync(order.Id)).Status;
            final.Should().Be(responses[0].StatusCode == HttpStatusCode.OK ? OrderStatus.Cancelled : OrderStatus.Shipping);
            if (final == OrderStatus.Cancelled)
                expectedStock += 2; // kho chỉ được trả khi đơn thật sự bị hủy
            (await StockOfAsync(book.Id)).Should().Be(expectedStock);
        }
    }

    [Fact]
    public async Task CancelVersusComplete_Parallel_NeverBothApply()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 2);
        (await ShipAsync(admin, order.Id)).StatusCode.Should().Be(HttpStatusCode.OK);

        // Đơn Shipping: hủy luôn bị từ chối, Complete thắng và SoldCount tăng một lần.
        var responses = await Task.WhenAll(CancelAsync(customer.Token, order.Id), AdminCancelAsync(admin, order.Id), CompleteAsync(admin, order.Id));

        responses[0].StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        responses[1].StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        responses[2].StatusCode.Should().Be(HttpStatusCode.OK);
        (await OrderInDbAsync(order.Id)).Status.Should().Be(OrderStatus.Completed);
        (await StockOfAsync(book.Id)).Should().Be(8);
        (await SoldCountOfAsync(book.Id)).Should().Be(2);
    }

    [Fact]
    public async Task Cancel_ParallelWithCheckoutOnSameBook_NeverLosesOrDuplicatesStock()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 2);
        var seller = await NewCustomerAsync("a@example.com");
        var buyer = await NewCustomerAsync("b@example.com");
        await AddToCartAsync(buyer, book.Id, 1);
        var order = await PlaceCodOrderAsync(seller, book.Id, 2); // kho về 0; checkout của buyer chỉ thành công nếu đơn này đã hủy xong

        var responses = await Task.WhenAll(CancelAsync(seller.Token, order.Id), CheckoutAsync(buyer));

        responses[0].StatusCode.Should().Be(HttpStatusCode.OK);
        var bought = responses[1].StatusCode == HttpStatusCode.Created ? 1 : 0;
        (await StockOfAsync(book.Id)).Should().Be(2 - bought);
    }
}
