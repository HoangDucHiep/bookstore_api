using System.Net;
using BookStore.Domain.Orders;
using BookStore.Infrastructure.VnPay;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Payments;

[Collection(PostgresCollection.Name)]
public class CreateVnPayPaymentTests(PostgresFixture postgres) : VnPayTestBase(postgres)
{
    private async Task<(Customer Customer, Domain.Orders.Order Stored, Application.Orders.OrderResponse Placed)> NewVnPayOrderAsync(
        string email = "a@example.com", int stock = 5)
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, price: 100_000, stock: stock);
        var customer = await NewCustomerAsync(email);
        var placed = await PlaceVnPayOrderAsync(customer, book.Id, 2);
        var stored = await Db.Orders.AsNoTracking().SingleAsync(o => o.Id == placed.Id);
        return (customer, stored, placed);
    }

    [Fact]
    public async Task Create_OwnPendingVnPayOrder_ReturnsSignedUrlWithServerSideData()
    {
        var (customer, stored, placed) = await NewVnPayOrderAsync();

        var payment = await ReadPaymentAsync(await CreatePaymentAsync(customer.Token, placed.Id));

        var query = ParseQuery(payment.PaymentUrl);
        payment.PaymentUrl.Should().StartWith(Options.BaseUrl + "?");
        new VnPayLibrary(Options).VerifySignature(query).Should().BeTrue();
        Param(query, "vnp_Amount").Should().Be("23000000"); // 230.000 VND x 100
        Param(query, "vnp_TmnCode").Should().Be(Options.TmnCode);
        Param(query, "vnp_ReturnUrl").Should().Be(Options.ReturnUrl);
        Param(query, "vnp_TxnRef").Should().Be(payment.TxnRef);
        Param(query, "vnp_ExpireDate").Should().Be(VnPayLibrary.FormatVietnamTime(stored.ExpiresAt!.Value));
        Param(query, "vnp_CreateDate").Should().Be(VnPayLibrary.FormatVietnamTime(Clock.UtcNow));
        Param(query, "vnp_IpAddr").Should().Be("127.0.0.1"); // TestServer không có RemoteIpAddress -> giá trị thay thế
        Param(query, "vnp_OrderInfo").Should().Be($"Thanh toan don hang {placed.OrderNumber.Replace('-', ' ')}");
        payment.ExpiresAt.Should().Be(stored.ExpiresAt.Value);
    }

    [Fact]
    public async Task Create_StoresPendingAttemptWithOrderTotalSnapshotAndUniqueTxnRef()
    {
        var (customer, stored, placed) = await NewVnPayOrderAsync();

        var payment = await ReadPaymentAsync(await CreatePaymentAsync(customer.Token, placed.Id));

        var attempt = await Db.PaymentTransactions.AsNoTracking().SingleAsync();
        attempt.OrderId.Should().Be(placed.Id);
        attempt.TxnRef.Should().Be(payment.TxnRef);
        attempt.Amount.Should().Be(stored.Total);
        attempt.Status.Should().Be(PaymentTransactionStatus.Pending);
        attempt.Provider.Should().Be("VNPay");
        payment.TxnRef.Should().NotBe(placed.Id.ToString()).And.NotBe(placed.OrderNumber)
            .And.StartWith(placed.OrderNumber.Replace("-", ""));
        payment.TxnRef.Length.Should().BeInRange(1, 100);
        // Order không đổi gì khi chỉ tạo attempt.
        var order = await Db.Orders.AsNoTracking().SingleAsync(o => o.Id == placed.Id);
        order.Status.Should().Be(OrderStatus.Pending);
        order.ExpiresAt.Should().Be(stored.ExpiresAt);
    }

    [Fact]
    public async Task Create_CalledTwice_CreatesTwoAttemptsWithDifferentTxnRefAndSameExpiry()
    {
        var (customer, stored, placed) = await NewVnPayOrderAsync();

        var first = await ReadPaymentAsync(await CreatePaymentAsync(customer.Token, placed.Id));
        var second = await ReadPaymentAsync(await CreatePaymentAsync(customer.Token, placed.Id));

        first.TxnRef.Should().NotBe(second.TxnRef);
        first.PaymentUrl.Should().NotBe(second.PaymentUrl);
        (await Db.PaymentTransactions.CountAsync(p => p.OrderId == placed.Id)).Should().Be(2);
        // ExpiresAt cố định từ lúc tạo đơn, không reset khi thanh toán lại.
        Param(ParseQuery(second.PaymentUrl), "vnp_ExpireDate").Should().Be(VnPayLibrary.FormatVietnamTime(stored.ExpiresAt!.Value));
    }

    [Fact]
    public async Task Create_ClientSentAmountAndTxnRef_AreIgnored()
    {
        var (customer, _, placed) = await NewVnPayOrderAsync();

        var payment = await ReadPaymentAsync(await CreatePaymentAsync(
            customer.Token, placed.Id, new { orderId = placed.Id, amount = 1, total = 1, txnRef = "HACKED", expiresAt = "2000-01-01T00:00:00Z" }));

        var query = ParseQuery(payment.PaymentUrl);
        Param(query, "vnp_Amount").Should().Be("23000000");
        Param(query, "vnp_TxnRef").Should().NotBe("HACKED");
        (await Db.PaymentTransactions.AsNoTracking().SingleAsync()).Amount.Should().Be(230_000m);
    }

    [Fact]
    public async Task Create_WithoutToken_Returns401AndCreatesNothing()
    {
        var (_, _, placed) = await NewVnPayOrderAsync();

        (await CreatePaymentAsync(null, placed.Id)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        (await Db.PaymentTransactions.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Create_EmptyOrderId_Returns400() =>
        (await CreatePaymentAsync(await SignUpCustomerAsync(), Guid.Empty)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [Fact]
    public async Task Create_OtherUsersOrder_Returns404AndCreatesNothing()
    {
        var (_, _, placed) = await NewVnPayOrderAsync();
        var other = await NewCustomerAsync("b@example.com");

        (await CreatePaymentAsync(other.Token, placed.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await Db.PaymentTransactions.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Create_UnknownOrder_Returns404()
    {
        var token = await SignUpCustomerAsync();

        (await CreatePaymentAsync(token, Guid.NewGuid())).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Create_ExpiredButNotYetSweptOrder_Returns422()
    {
        var (customer, _, placed) = await NewVnPayOrderAsync();
        var past = Clock.UtcNow.AddMinutes(-1);
        await Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Orders" SET "ExpiresAt" = {past} WHERE "Id" = {placed.Id}""");

        (await CreatePaymentAsync(customer.Token, placed.Id)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        (await Db.PaymentTransactions.CountAsync()).Should().Be(0);
    }

    [Theory]
    [InlineData("Expired", "Unpaid", HttpStatusCode.UnprocessableEntity)]
    [InlineData("Cancelled", "Unpaid", HttpStatusCode.UnprocessableEntity)]
    [InlineData("Processing", "Unpaid", HttpStatusCode.UnprocessableEntity)]
    [InlineData("Processing", "Paid", HttpStatusCode.Conflict)]
    [InlineData("Expired", "Paid", HttpStatusCode.Conflict)]
    public async Task Create_OrderNoLongerPayable_IsRejected(string status, string paymentStatus, HttpStatusCode expected)
    {
        var (customer, _, placed) = await NewVnPayOrderAsync();
        await Db.Database.ExecuteSqlInterpolatedAsync(
            $"""UPDATE "Orders" SET "Status" = {status}, "PaymentStatus" = {paymentStatus} WHERE "Id" = {placed.Id}""");

        (await CreatePaymentAsync(customer.Token, placed.Id)).StatusCode.Should().Be(expected);

        (await Db.PaymentTransactions.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Create_AfterCustomerCancelled_Returns422()
    {
        var (customer, _, placed) = await NewVnPayOrderAsync();
        (await SendAsync(HttpMethod.Post, $"{OrdersUrl}/{placed.Id}/cancel", customer.Token)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await CreatePaymentAsync(customer.Token, placed.Id)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Create_CodOrder_Returns422()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);
        var cod = await ReadOrderAsync(await CheckoutAsync(customer));

        (await CreatePaymentAsync(customer.Token, cod.Id)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        (await Db.PaymentTransactions.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Create_ConcurrentCalls_EachGetsItsOwnAttempt()
    {
        var (customer, _, placed) = await NewVnPayOrderAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => CreatePaymentAsync(customer.Token, placed.Id)));

        var payments = new List<Application.Payments.CreateVnPayPaymentResponse>();
        foreach (var response in responses)
            payments.Add(await ReadPaymentAsync(response));
        payments.Select(p => p.TxnRef).Distinct().Should().HaveCount(5);
        (await Db.PaymentTransactions.CountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Create_SecretsAndFullSignatureNeverAppearInLogs()
    {
        var (customer, _, placed) = await NewVnPayOrderAsync();

        var response = await CreatePaymentAsync(customer.Token, placed.Id);
        var payment = await ReadPaymentAsync(response);
        // Gọi thêm một lần lỗi để các đường log lỗi cũng được quét.
        await CreatePaymentAsync(customer.Token, Guid.NewGuid());

        var signature = Param(ParseQuery(payment.PaymentUrl), "vnp_SecureHash");
        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContain(TestHashSecret);
        Logs.Messages.Should().NotBeEmpty();
        Logs.Messages.Should().AllSatisfy(m =>
        {
            m.Should().NotContain(TestHashSecret);
            m.Should().NotContain(signature);
        });
    }
}
