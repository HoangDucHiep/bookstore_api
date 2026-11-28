using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BookStore.Application.Orders;
using BookStore.Domain.Orders;
using BookStore.Infrastructure.VnPay;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Payments;

/// <summary>Helper dựng callback VNPay có chữ ký (đúng như VNPay gửi) và đọc phản hồi RspCode/Message.</summary>
public abstract class VnPayIpnTestBase(PostgresFixture postgres) : VnPayTestBase(postgres)
{
    protected const string IpnUrl = "/api/v1/payments/vnpay/ipn";
    protected const string ReturnUrl = "/api/v1/payments/vnpay/return";

    protected sealed record PlacedPayment(Customer Customer, OrderResponse Order, string TxnRef, Guid BookId);

    /// <summary>Tạo đơn VNPay (2 cuốn × 100.000 + ship 30.000 = 230.000) và một attempt đang chờ.</summary>
    protected async Task<PlacedPayment> NewPendingPaymentAsync(string email = "a@example.com", int stock = 5)
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, price: 100_000, stock: stock);
        var customer = await NewCustomerAsync(email);
        var order = await PlaceVnPayOrderAsync(customer, book.Id, 2);
        var payment = await ReadPaymentAsync(await CreatePaymentAsync(customer.Token, order.Id));
        return new PlacedPayment(customer, order, payment.TxnRef, book.Id);
    }

    /// <summary>Query callback đã ký bằng HashSecret test; <paramref name="overrides"/> thay/thêm tham số TRƯỚC khi ký.</summary>
    protected static string SignedQuery(string txnRef, long amountVnd, string responseCode = "00", IDictionary<string, string>? overrides = null)
    {
        var parameters = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_TmnCode"] = Options.TmnCode,
            ["vnp_Amount"] = (amountVnd * 100).ToString(),
            ["vnp_BankCode"] = "NCB",
            ["vnp_BankTranNo"] = "VNP14123456",
            ["vnp_CardType"] = "ATM",
            ["vnp_OrderInfo"] = "Thanh toan don hang",
            ["vnp_PayDate"] = "20261128103000",
            ["vnp_ResponseCode"] = responseCode,
            ["vnp_TransactionNo"] = "14123456",
            ["vnp_TransactionStatus"] = responseCode == "00" ? "00" : "02",
            ["vnp_TxnRef"] = txnRef,
        };
        foreach (var (key, value) in overrides ?? new Dictionary<string, string>())
            parameters[key] = value;

        var signData = string.Join('&', parameters.Select(p => $"{VnPayLibrary.Encode(p.Key)}={VnPayLibrary.Encode(p.Value)}"));
        var hash = Convert.ToHexStringLower(HMACSHA512.HashData(Encoding.UTF8.GetBytes(TestHashSecret), Encoding.UTF8.GetBytes(signData)));
        return $"?{signData}&vnp_SecureHash={hash}";
    }

    protected async Task<(HttpStatusCode Status, string Code, string Message)> CallIpnAsync(string query)
    {
        var response = await SendAsync(HttpMethod.Get, IpnUrl + query, null);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        return (response.StatusCode, body.GetProperty("RspCode").GetString()!, body.GetProperty("Message").GetString()!);
    }

    protected Task<Order> OrderAsync(Guid id) => Db.Orders.AsNoTracking().SingleAsync(o => o.Id == id);

    protected Task<PaymentTransaction> AttemptAsync(string txnRef) => Db.PaymentTransactions.AsNoTracking().SingleAsync(p => p.TxnRef == txnRef);

    protected Task<int> PaymentEmailCountAsync() =>
        Db.EmailOutbox.AsNoTracking().CountAsync(e => e.Subject.Contains("Thanh toán đơn hàng"));

    protected async Task AssertOrderUntouchedAsync(Guid orderId)
    {
        var order = await OrderAsync(orderId);
        order.Status.Should().Be(OrderStatus.Pending);
        order.PaymentStatus.Should().Be(PaymentStatus.Unpaid);
        order.PaidAt.Should().BeNull();
    }
}
