using System.Net;
using System.Text.Json;
using BookStore.IntegrationTests.Infrastructure;
using BookStore.IntegrationTests.Orders;
using FluentAssertions;

namespace BookStore.IntegrationTests.Payments;

/// <summary>Không cấu hình VnPay: app vẫn chạy, COD vẫn dùng được, còn VNPay báo "chưa cấu hình" rõ ràng (503) và không tạo/trừ gì.</summary>
[Collection(PostgresCollection.Name)]
public class VnPayNotConfiguredTests(PostgresFixture postgres) : CheckoutTestBase(postgres)
{
    [Fact]
    public async Task Checkout_VnPay_Returns503AndLeavesStockAndCartUntouched()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 2);

        var response = await CheckoutAsync(customer, paymentMethod: "VNPay");

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await ReadProblemAsync(response)).GetProperty("detail").GetString().Should().Contain("chưa được cấu hình");
        (await StockOfAsync(book.Id)).Should().Be(5);
        (await CartItemCountAsync(customer)).Should().Be(1);
        (await OrderCountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Checkout_Cod_StillWorks()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);

        (await CheckoutAsync(customer)).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task CreatePayment_Returns503()
    {
        var token = await SignUpCustomerAsync();

        var response = await SendAsync(HttpMethod.Post, "/api/v1/payments/vnpay/create", token, new { orderId = Guid.NewGuid() });

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("status").GetInt32().Should().Be(503);
    }

    [Fact]
    public async Task Ipn_NotConfigured_Returns99SoVnPayRetries()
    {
        var response = await SendAsync(HttpMethod.Get, "/api/v1/payments/vnpay/ipn?vnp_TxnRef=X&vnp_Amount=100&vnp_ResponseCode=00&vnp_SecureHash=abc", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("RspCode").GetString().Should().Be("99");
    }

    [Fact]
    public async Task Return_NotConfigured_Returns503()
    {
        var response = await SendAsync(HttpMethod.Get, "/api/v1/payments/vnpay/return", null);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }
}
