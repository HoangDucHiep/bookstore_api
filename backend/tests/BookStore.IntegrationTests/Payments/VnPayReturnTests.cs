using System.Net;
using System.Text.Json;
using BookStore.Domain.Orders;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Payments;

[Collection(PostgresCollection.Name)]
public class VnPayReturnTests(PostgresFixture postgres) : VnPayIpnTestBase(postgres)
{
    private async Task<JsonElement> CallReturnAsync(string query)
    {
        var response = await SendAsync(HttpMethod.Get, ReturnUrl + query, null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    [Fact]
    public async Task Return_SuccessfulSignedCallback_ShowsResultButChangesNothing()
    {
        var p = await NewPendingPaymentAsync();

        var body = await CallReturnAsync(SignedQuery(p.TxnRef, 230_000));

        body.GetProperty("signatureValid").GetBoolean().Should().BeTrue();
        body.GetProperty("success").GetBoolean().Should().BeTrue();
        body.GetProperty("txnRef").GetString().Should().Be(p.TxnRef);
        body.GetProperty("amount").GetDecimal().Should().Be(230_000m);
        await AssertOrderUntouchedAsync(p.Order.Id);
        var attempt = await AttemptAsync(p.TxnRef);
        attempt.Status.Should().Be(PaymentTransactionStatus.Pending);
        attempt.RawData.Should().BeNull();
        (await PaymentEmailCountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Return_FailedCallback_ShowsFailureAndChangesNothing()
    {
        var p = await NewPendingPaymentAsync();

        var body = await CallReturnAsync(SignedQuery(p.TxnRef, 230_000, "24"));

        body.GetProperty("success").GetBoolean().Should().BeFalse();
        body.GetProperty("message").GetString().Should().Contain("hủy");
        (await AttemptAsync(p.TxnRef)).Status.Should().Be(PaymentTransactionStatus.Pending);
        await AssertOrderUntouchedAsync(p.Order.Id);
    }

    [Fact]
    public async Task Return_InvalidSignature_ReportsInvalidAndChangesNothing()
    {
        var p = await NewPendingPaymentAsync();

        var body = await CallReturnAsync(SignedQuery(p.TxnRef, 230_000).Replace("vnp_BankCode=NCB", "vnp_BankCode=EVIL"));

        body.GetProperty("signatureValid").GetBoolean().Should().BeFalse();
        body.GetProperty("success").GetBoolean().Should().BeFalse();
        body.GetProperty("txnRef").ValueKind.Should().Be(JsonValueKind.Null);
        await AssertOrderUntouchedAsync(p.Order.Id);
    }

    [Fact]
    public async Task Return_NoQuery_ReportsInvalid()
    {
        var body = await CallReturnAsync("");

        body.GetProperty("signatureValid").GetBoolean().Should().BeFalse();
    }
}
