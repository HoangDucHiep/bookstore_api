using System.Net;
using BookStore.Domain.Orders;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Payments;

[Collection(PostgresCollection.Name)]
public class VnPayIpnTests(PostgresFixture postgres) : VnPayIpnTestBase(postgres)
{
    [Fact]
    public async Task Ipn_Success_MarksOrderProcessingPaidAndAttemptSucceeded()
    {
        var p = await NewPendingPaymentAsync();

        var (status, code, message) = await CallIpnAsync(SignedQuery(p.TxnRef, 230_000));

        status.Should().Be(HttpStatusCode.OK);
        (code, message).Should().Be(("00", "Confirm Success"));
        var order = await OrderAsync(p.Order.Id);
        order.Status.Should().Be(OrderStatus.Processing);
        order.PaymentStatus.Should().Be(PaymentStatus.Paid);
        order.PaidAt.Should().BeCloseTo(Clock.UtcNow, TimeSpan.FromMilliseconds(1));
        var attempt = await AttemptAsync(p.TxnRef);
        attempt.Status.Should().Be(PaymentTransactionStatus.Succeeded);
        attempt.ResponseCode.Should().Be("00");
        attempt.BankCode.Should().Be("NCB");
        attempt.ProviderTransactionNo.Should().Be("14123456");
        attempt.PayDate.Should().Be(new DateTime(2026, 11, 28, 3, 30, 0, DateTimeKind.Utc)); // 10:30 giờ VN
        attempt.RawData.Should().Contain("vnp_TxnRef").And.Contain(p.TxnRef).And.NotContain("vnp_SecureHash");
        (await PaymentEmailCountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Ipn_RepeatedForSameTxnRef_ProcessesExactlyOnce()
    {
        var p = await NewPendingPaymentAsync();
        var query = SignedQuery(p.TxnRef, 230_000);

        var first = await CallIpnAsync(query);
        var paidAt = (await OrderAsync(p.Order.Id)).PaidAt;
        Clock.UtcNow = Clock.UtcNow.AddMinutes(5);
        var second = await CallIpnAsync(query);

        first.Code.Should().Be("00");
        (second.Code, second.Message).Should().Be(("02", "Order already confirmed"));
        (await OrderAsync(p.Order.Id)).PaidAt.Should().Be(paidAt);
        (await PaymentEmailCountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Ipn_ConcurrentCallsForSameTxnRef_ProcessesExactlyOnce()
    {
        var p = await NewPendingPaymentAsync();
        var query = SignedQuery(p.TxnRef, 230_000);

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => CallIpnAsync(query)));

        results.Count(r => r.Code == "00").Should().Be(1);
        results.Count(r => r.Code == "02").Should().Be(7);
        (await OrderAsync(p.Order.Id)).Status.Should().Be(OrderStatus.Processing);
        (await PaymentEmailCountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Ipn_InvalidSignature_Returns97AndChangesNothing()
    {
        var p = await NewPendingPaymentAsync();
        var tampered = SignedQuery(p.TxnRef, 230_000).Replace("vnp_BankCode=NCB", "vnp_BankCode=EVIL");

        var (_, code, message) = await CallIpnAsync(tampered);

        (code, message).Should().Be(("97", "Invalid signature"));
        await AssertOrderUntouchedAsync(p.Order.Id);
        (await AttemptAsync(p.TxnRef)).Status.Should().Be(PaymentTransactionStatus.Pending);
    }

    [Fact]
    public async Task Ipn_MissingSignature_Returns97()
    {
        var p = await NewPendingPaymentAsync();
        var unsigned = SignedQuery(p.TxnRef, 230_000)[..SignedQuery(p.TxnRef, 230_000).IndexOf("&vnp_SecureHash", StringComparison.Ordinal)];

        (await CallIpnAsync(unsigned)).Code.Should().Be("97");
    }

    [Fact]
    public async Task Ipn_UnknownTxnRef_Returns01()
    {
        await NewPendingPaymentAsync();

        var (_, code, message) = await CallIpnAsync(SignedQuery("DOESNOTEXIST123", 230_000));

        (code, message).Should().Be(("01", "Order not found"));
    }

    [Theory]
    [InlineData(229_000)]
    [InlineData(1)]
    [InlineData(230_001)]
    public async Task Ipn_WrongAmount_Returns04KeepsOrderPendingAndStoresRawData(long amount)
    {
        var p = await NewPendingPaymentAsync();

        var (_, code, message) = await CallIpnAsync(SignedQuery(p.TxnRef, amount));

        (code, message).Should().Be(("04", "invalid amount"));
        await AssertOrderUntouchedAsync(p.Order.Id);
        var attempt = await AttemptAsync(p.TxnRef);
        attempt.Status.Should().Be(PaymentTransactionStatus.Pending);
        attempt.RawData.Should().Contain(p.TxnRef);
    }

    [Fact]
    public async Task Ipn_AmountNotMultipleOf100_Returns04()
    {
        var p = await NewPendingPaymentAsync();
        var query = SignedQuery(p.TxnRef, 230_000, overrides: new Dictionary<string, string> { ["vnp_Amount"] = "23000050" });

        (await CallIpnAsync(query)).Code.Should().Be("04");
        await AssertOrderUntouchedAsync(p.Order.Id);
    }

    [Fact]
    public async Task Ipn_MissingRequiredParams_Returns99()
    {
        var p = await NewPendingPaymentAsync();
        var query = SignedQuery(p.TxnRef, 230_000, overrides: new Dictionary<string, string> { ["vnp_ResponseCode"] = "" });

        (await CallIpnAsync(query)).Code.Should().Be("99");
        await AssertOrderUntouchedAsync(p.Order.Id);
    }

    [Fact]
    public async Task Ipn_FailureCode_MarksAttemptFailedKeepsOrderPendingAndAllowsRetry()
    {
        var p = await NewPendingPaymentAsync();

        var (_, code, _) = await CallIpnAsync(SignedQuery(p.TxnRef, 230_000, "24"));

        code.Should().Be("00");
        var attempt = await AttemptAsync(p.TxnRef);
        attempt.Status.Should().Be(PaymentTransactionStatus.Failed);
        attempt.ResponseCode.Should().Be("24");
        attempt.RawData.Should().Contain("\"vnp_ResponseCode\": \"24\"");
        await AssertOrderUntouchedAsync(p.Order.Id);
        (await PaymentEmailCountAsync()).Should().Be(0);

        // Khách thanh toán lại bằng attempt mới rồi thành công.
        var retry = await ReadPaymentAsync(await CreatePaymentAsync(p.Customer.Token, p.Order.Id));
        (await CallIpnAsync(SignedQuery(retry.TxnRef, 230_000))).Code.Should().Be("00");
        (await OrderAsync(p.Order.Id)).PaymentStatus.Should().Be(PaymentStatus.Paid);
    }

    [Fact]
    public async Task Ipn_ResponseOkButTransactionStatusNotOk_IsTreatedAsFailure()
    {
        var p = await NewPendingPaymentAsync();
        var query = SignedQuery(p.TxnRef, 230_000, overrides: new Dictionary<string, string> { ["vnp_TransactionStatus"] = "02" });

        (await CallIpnAsync(query)).Code.Should().Be("00");

        (await AttemptAsync(p.TxnRef)).Status.Should().Be(PaymentTransactionStatus.Failed);
        await AssertOrderUntouchedAsync(p.Order.Id);
    }

    [Fact]
    public async Task Ipn_SuccessAfterOrderExpired_KeepsExpiredMarksPaidAndLogsWarning()
    {
        var p = await NewPendingPaymentAsync();
        var stockBefore = await StockOfAsync(p.BookId);
        await Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Orders" SET "Status" = 'Expired' WHERE "Id" = {p.Order.Id}""");

        var (_, code, _) = await CallIpnAsync(SignedQuery(p.TxnRef, 230_000));

        code.Should().Be("00");
        var order = await OrderAsync(p.Order.Id);
        order.Status.Should().Be(OrderStatus.Expired);
        order.PaymentStatus.Should().Be(PaymentStatus.Paid);
        (await AttemptAsync(p.TxnRef)).Status.Should().Be(PaymentTransactionStatus.Succeeded);
        (await StockOfAsync(p.BookId)).Should().Be(stockBefore); // không trừ kho lại, không hoàn thêm
        Logs.Messages.Should().Contain(m => m.Contains("Thanh toán đến muộn") && m.Contains(p.Order.OrderNumber));
        (await PaymentEmailCountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Ipn_SuccessAfterCustomerCancelled_KeepsCancelledMarksPaidAndDoesNotRestoreStockTwice()
    {
        var p = await NewPendingPaymentAsync(stock: 5);
        (await SendAsync(HttpMethod.Post, $"{OrdersUrl}/{p.Order.Id}/cancel", p.Customer.Token)).StatusCode.Should().Be(HttpStatusCode.OK);
        var stockAfterCancel = await StockOfAsync(p.BookId);
        stockAfterCancel.Should().Be(5);

        var (_, code, _) = await CallIpnAsync(SignedQuery(p.TxnRef, 230_000));

        code.Should().Be("00");
        var order = await OrderAsync(p.Order.Id);
        order.Status.Should().Be(OrderStatus.Cancelled);
        order.PaymentStatus.Should().Be(PaymentStatus.Paid);
        (await StockOfAsync(p.BookId)).Should().Be(stockAfterCancel);
        Logs.Messages.Should().Contain(m => m.Contains("Thanh toán đến muộn"));
        // Lặp lại IPN không đổi gì thêm.
        (await CallIpnAsync(SignedQuery(p.TxnRef, 230_000))).Code.Should().Be("02");
        (await StockOfAsync(p.BookId)).Should().Be(stockAfterCancel);
    }

    [Fact]
    public async Task Ipn_SecondAttemptPaidAfterOrderAlreadyPaid_RecordsAttemptWithoutChangingOrder()
    {
        var p = await NewPendingPaymentAsync();
        var second = await ReadPaymentAsync(await CreatePaymentAsync(p.Customer.Token, p.Order.Id));
        (await CallIpnAsync(SignedQuery(p.TxnRef, 230_000))).Code.Should().Be("00");
        var paidAt = (await OrderAsync(p.Order.Id)).PaidAt;

        (await CallIpnAsync(SignedQuery(second.TxnRef, 230_000))).Code.Should().Be("00");

        (await AttemptAsync(second.TxnRef)).Status.Should().Be(PaymentTransactionStatus.Succeeded);
        var order = await OrderAsync(p.Order.Id);
        order.Status.Should().Be(OrderStatus.Processing);
        order.PaidAt.Should().Be(paidAt);
        (await PaymentEmailCountAsync()).Should().Be(1);
        Logs.Messages.Should().Contain(m => m.Contains("Thanh toán thừa"));
    }

    [Fact]
    public async Task Ipn_IsAnonymousAndNeverLogsSecretOrFullSignature()
    {
        var p = await NewPendingPaymentAsync();
        var query = SignedQuery(p.TxnRef, 230_000);
        var signature = query[(query.IndexOf("vnp_SecureHash=", StringComparison.Ordinal) + "vnp_SecureHash=".Length)..];

        await CallIpnAsync(query);
        await CallIpnAsync(query.Replace("vnp_BankCode=NCB", "vnp_BankCode=X")); // sai chữ ký
        await CallIpnAsync(SignedQuery("NOPE", 230_000));

        Logs.Messages.Should().NotBeEmpty();
        Logs.Messages.Should().AllSatisfy(m =>
        {
            m.Should().NotContain(TestHashSecret);
            m.Should().NotContain(signature);
        });
    }
}
