using System.Net.Http.Json;
using BookStore.Application.Orders;
using BookStore.Application.Payments;
using BookStore.Infrastructure.VnPay;
using BookStore.IntegrationTests.Infrastructure;
using BookStore.IntegrationTests.Orders;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;

namespace BookStore.IntegrationTests.Payments;

/// <summary>Cấu hình VNPay giả (khóa chỉ dành cho test) + helper tạo đơn VNPay và gọi create-payment.</summary>
public abstract class VnPayTestBase(PostgresFixture postgres) : CheckoutTestBase(postgres)
{
    protected const string CreateUrl = "/api/v1/payments/vnpay/create";
    protected const string TestHashSecret = "TEST-ONLY-HASH-SECRET-0123456789";
    protected const int ExpiryMinutes = 20;

    protected readonly CapturingLogSink Logs = new();

    protected static readonly VnPayOptions Options = new()
    {
        TmnCode = "TESTTMN1",
        HashSecret = TestHashSecret,
        BaseUrl = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html",
        ReturnUrl = "https://localhost:5001/api/v1/payments/vnpay/return",
    };

    protected override IReadOnlyDictionary<string, string> ExtraSettings => new Dictionary<string, string>(base.ExtraSettings)
    {
        ["VnPay:TmnCode"] = Options.TmnCode,
        ["VnPay:HashSecret"] = Options.HashSecret,
        ["VnPay:BaseUrl"] = Options.BaseUrl,
        ["VnPay:ReturnUrl"] = Options.ReturnUrl,
        ["Order:PendingExpiryMinutes"] = ExpiryMinutes.ToString(),
    };

    protected override void ConfigureExtraServices(IServiceCollection services)
    {
        base.ConfigureExtraServices(services);
        services.AddSingleton<ILogEventSink>(Logs);
    }

    protected async Task<OrderResponse> PlaceVnPayOrderAsync(Customer customer, Guid bookId, int quantity = 1)
    {
        await AddToCartAsync(customer, bookId, quantity);
        return await ReadOrderAsync(await CheckoutAsync(customer, paymentMethod: "VNPay"));
    }

    protected Task<HttpResponseMessage> CreatePaymentAsync(string? token, Guid orderId, object? body = null) =>
        SendAsync(HttpMethod.Post, CreateUrl, token, body ?? new { orderId });

    protected static async Task<CreateVnPayPaymentResponse> ReadPaymentAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<CreateVnPayPaymentResponse>())!;
    }

    /// <summary>Tách query của URL thanh toán thành cặp đã giải mã (đúng như VNPay sẽ nhận).</summary>
    protected static List<KeyValuePair<string, string?>> ParseQuery(string url) =>
        url[(url.IndexOf('?') + 1)..].Split('&')
            .Select(p => p.Split('=', 2))
            .Select(p => KeyValuePair.Create(p[0], (string?)Uri.UnescapeDataString(p[1].Replace('+', ' '))))
            .ToList();

    protected static string Param(IEnumerable<KeyValuePair<string, string?>> query, string key) =>
        query.Single(p => p.Key == key).Value!;
}
