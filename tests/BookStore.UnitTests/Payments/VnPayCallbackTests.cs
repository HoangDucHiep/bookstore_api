using BookStore.Application.Payments;
using FluentAssertions;

namespace BookStore.UnitTests.Payments;

public class VnPayCallbackTests
{
    private static List<KeyValuePair<string, string?>> Query(params (string Key, string? Value)[] pairs) =>
        pairs.Select(p => KeyValuePair.Create(p.Key, p.Value)).ToList();

    private static List<KeyValuePair<string, string?>> Valid() => Query(
        ("vnp_TxnRef", "BK1"), ("vnp_Amount", "23000000"), ("vnp_ResponseCode", "00"), ("vnp_TransactionStatus", "00"),
        ("vnp_TransactionNo", "14123456"), ("vnp_BankCode", "NCB"), ("vnp_PayDate", "20210801153333"),
        ("vnp_SecureHash", "abc"), ("other", "x"));

    [Fact]
    public void TryParse_ValidCallback_ReadsFields()
    {
        var callback = VnPayCallback.TryParse(Valid())!;

        callback.TxnRef.Should().Be("BK1");
        callback.Amount.Should().Be(23_000_000);
        callback.TransactionNo.Should().Be("14123456");
        callback.BankCode.Should().Be("NCB");
        callback.PayDateUtc.Should().Be(new DateTime(2021, 8, 1, 8, 33, 33, DateTimeKind.Utc)); // 15:33:33 giờ VN
        callback.IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData("vnp_TxnRef")]
    [InlineData("vnp_Amount")]
    [InlineData("vnp_ResponseCode")]
    public void TryParse_MissingRequiredField_ReturnsNull(string missing) =>
        VnPayCallback.TryParse(Valid().Where(p => p.Key != missing).ToList()).Should().BeNull();

    [Theory]
    [InlineData("abc")]
    [InlineData("-100")]
    [InlineData("0")]
    [InlineData("12.5")]
    [InlineData("99999999999999999999")]
    public void TryParse_BadAmount_ReturnsNull(string amount)
    {
        var query = Valid().Select(p => p.Key == "vnp_Amount" ? KeyValuePair.Create(p.Key, (string?)amount) : p).ToList();

        VnPayCallback.TryParse(query).Should().BeNull();
    }

    [Theory]
    [InlineData("00", "00", true)]
    [InlineData("00", null, true)]
    [InlineData("00", "02", false)]
    [InlineData("24", "02", false)]
    [InlineData("07", "00", false)]
    public void IsSuccess_RequiresResponseCodeAndTransactionStatusOk(string response, string? status, bool expected)
    {
        var query = Valid().Where(p => p.Key != "vnp_ResponseCode" && p.Key != "vnp_TransactionStatus").ToList();
        query.Add(KeyValuePair.Create("vnp_ResponseCode", (string?)response));
        if (status is not null)
            query.Add(KeyValuePair.Create("vnp_TransactionStatus", (string?)status));

        VnPayCallback.TryParse(query)!.IsSuccess.Should().Be(expected);
    }

    [Theory]
    [InlineData("20211301153333")]
    [InlineData("")]
    [InlineData("2021-08-01")]
    public void TryParse_BadPayDate_YieldsNullDateButStillParses(string payDate)
    {
        var query = Valid().Select(p => p.Key == "vnp_PayDate" ? KeyValuePair.Create(p.Key, (string?)payDate) : p).ToList();

        VnPayCallback.TryParse(query)!.PayDateUtc.Should().BeNull();
    }

    [Fact]
    public void ToRawJson_ExcludesSignatureAndNonVnPayParams()
    {
        var json = VnPayCallback.ToRawJson(Valid());

        json.Should().Contain("vnp_TxnRef").And.Contain("BK1");
        json.Should().NotContain("vnp_SecureHash").And.NotContain("abc").And.NotContain("other");
    }
}
