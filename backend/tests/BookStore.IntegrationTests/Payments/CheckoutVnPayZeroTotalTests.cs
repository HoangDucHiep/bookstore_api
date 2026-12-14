using System.Net;
using BookStore.Domain.Orders;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Payments;

/// <summary>VNPay không nhận 0 đồng: checkout VNPay có Total = 0 (coupon 100% + phí ship 0) bị từ chối và không để lại gì.</summary>
[Collection(PostgresCollection.Name)]
public class CheckoutVnPayZeroTotalTests(PostgresFixture postgres) : VnPayTestBase(postgres)
{
    protected override IReadOnlyDictionary<string, string> ExtraSettings => new Dictionary<string, string>(base.ExtraSettings)
    {
        ["Shipping:Fee"] = "0",
    };

    [Fact]
    public async Task Checkout_VnPayWithZeroTotal_Returns422AndTouchesNothing()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, price: 100_000, stock: 5);
        await CreateCouponAsync(admin, "FREE100", value: 100, usageLimit: 3);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);

        var response = await CheckoutAsync(customer, couponCode: "FREE100", paymentMethod: "VNPay");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ReadProblemAsync(response)).GetProperty("detail").GetString().Should().Contain("COD");
        (await StockOfAsync(book.Id)).Should().Be(5);
        (await Db.Coupons.AsNoTracking().SingleAsync(c => c.Code == "FREE100")).UsedCount.Should().Be(0);
        (await Db.CouponUsages.CountAsync()).Should().Be(0);
        (await CartItemCountAsync(customer)).Should().Be(1);
        (await OrderCountAsync()).Should().Be(0);
        (await Db.EmailOutbox.CountAsync(e => e.TemplateName == "order-placed")).Should().Be(0);
    }

    [Fact]
    public async Task Checkout_CodWithSameZeroTotalCart_StillSucceeds()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, price: 100_000, stock: 5);
        await CreateCouponAsync(admin, "FREE100", value: 100, usageLimit: 3);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);

        var order = await ReadOrderAsync(await CheckoutAsync(customer, couponCode: "FREE100"));

        order.Total.Should().Be(0m);
        order.Status.Should().Be(OrderStatus.Processing);
        (await StockOfAsync(book.Id)).Should().Be(4);
    }
}
