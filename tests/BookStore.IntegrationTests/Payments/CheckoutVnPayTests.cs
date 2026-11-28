using System.Net;
using BookStore.Domain.Email;
using BookStore.Domain.Orders;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Payments;

[Collection(PostgresCollection.Name)]
public class CheckoutVnPayTests(PostgresFixture postgres) : VnPayTestBase(postgres)
{
    [Fact]
    public async Task Checkout_VnPay_CreatesPendingUnpaidOrderWithConfiguredExpiry()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, price: 100_000, stock: 5);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 2);
        var before = Clock.UtcNow;

        var order = await ReadOrderAsync(await CheckoutAsync(customer, paymentMethod: "VNPay"));

        order.Status.Should().Be(OrderStatus.Pending);
        order.PaymentStatus.Should().Be(PaymentStatus.Unpaid);
        order.PaymentMethod.Should().Be(PaymentMethod.VNPay);
        order.ExpiresAt.Should().NotBeNull();
        order.ExpiresAt!.Value.Should().BeCloseTo(before.AddMinutes(ExpiryMinutes), TimeSpan.FromMilliseconds(5));
        order.Total.Should().Be(230_000m); // 2 x 100.000 + phí ship 30.000

        var stored = await Db.Orders.AsNoTracking().SingleAsync(o => o.Id == order.Id);
        stored.Status.Should().Be(OrderStatus.Pending);
        stored.ExpiresAt.Should().BeCloseTo(order.ExpiresAt.Value, TimeSpan.FromMilliseconds(5));
        (await StockOfAsync(book.Id)).Should().Be(3);
        (await CartItemCountAsync(customer)).Should().Be(0);
        (await Db.PaymentTransactions.CountAsync()).Should().Be(0); // attempt chỉ sinh khi gọi create-payment
    }

    [Fact]
    public async Task Checkout_VnPay_EnqueuesOrderPlacedEmailInSameTransaction()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var customer = await NewCustomerAsync("a@example.com");

        var order = await PlaceVnPayOrderAsync(customer, book.Id);

        var emails = await Db.EmailOutbox.AsNoTracking()
            .Where(e => e.ToEmail == customer.Email && e.TemplateName == "order-placed").ToListAsync();
        emails.Should().ContainSingle().Which.Subject.Should().Contain(order.OrderNumber);
    }

    [Fact]
    public async Task Checkout_VnPayWithCoupon_IncrementsUsageAndStoresDiscount()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, price: 100_000, stock: 5);
        await CreateCouponAsync(admin, "SALE10", usageLimit: 1);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);

        var order = await ReadOrderAsync(await CheckoutAsync(customer, couponCode: "sale10", paymentMethod: "VNPay"));

        order.DiscountAmount.Should().Be(10_000m);
        (await Db.Coupons.AsNoTracking().SingleAsync(c => c.Code == "SALE10")).UsedCount.Should().Be(1);
        (await Db.CouponUsages.CountAsync(u => u.OrderId == order.Id)).Should().Be(1);
    }

    [Fact]
    public async Task Checkout_VnPayOutOfStock_Returns409AndCreatesNothing()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 1);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);
        await Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Books" SET "Stock" = 0 WHERE "Id" = {book.Id}""");

        var response = await CheckoutAsync(customer, paymentMethod: "VNPay");

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await OrderCountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Checkout_Cod_RemainsProcessingWithoutExpiry()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);

        var order = await ReadOrderAsync(await CheckoutAsync(customer));

        order.Status.Should().Be(OrderStatus.Processing);
        order.ExpiresAt.Should().BeNull();
    }
}
