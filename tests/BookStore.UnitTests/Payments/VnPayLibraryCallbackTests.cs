using System.Security.Cryptography;
using System.Text;
using BookStore.Infrastructure.VnPay;
using FluentAssertions;

namespace BookStore.UnitTests.Payments;

/// <summary>Các điểm mở từ #21: tham số rỗng khi verify callback và cách URL-encode ~ ! * ( ).</summary>
public class VnPayLibraryCallbackTests
{
    private const string Secret = "TESTSECRETKEY";

    private static VnPayLibrary Library() => new(new VnPayOptions
    {
        TmnCode = "DEMOV210",
        HashSecret = Secret,
        BaseUrl = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html",
        ReturnUrl = "https://localhost:5001/api/v1/payments/vnpay/return",
    });

    private static string Hmac(string data) =>
        Convert.ToHexStringLower(HMACSHA512.HashData(Encoding.UTF8.GetBytes(Secret), Encoding.UTF8.GetBytes(data)));

    private static List<KeyValuePair<string, string?>> Callback(string signData) =>
    [
        KeyValuePair.Create<string, string?>("vnp_Amount", "23000000"),
        KeyValuePair.Create<string, string?>("vnp_BankTranNo", ""),
        KeyValuePair.Create<string, string?>("vnp_ResponseCode", "00"),
        KeyValuePair.Create<string, string?>("vnp_TxnRef", "BK1"),
        KeyValuePair.Create<string, string?>("vnp_SecureHash", Hmac(signData)),
    ];

    // Mẫu PHP và .NET của VNPay khác nhau ở tham số rỗng (PHP ký "key=", Java/.NET bỏ qua), nên chấp nhận cả hai cách ký.
    [Fact]
    public void VerifySignature_EmptyValueSignedWithEmptyIncluded_ReturnsTrue() =>
        Library().VerifySignature(Callback("vnp_Amount=23000000&vnp_BankTranNo=&vnp_ResponseCode=00&vnp_TxnRef=BK1")).Should().BeTrue();

    [Fact]
    public void VerifySignature_EmptyValueSignedWithEmptyOmitted_ReturnsTrue() =>
        Library().VerifySignature(Callback("vnp_Amount=23000000&vnp_ResponseCode=00&vnp_TxnRef=BK1")).Should().BeTrue();

    [Fact]
    public void VerifySignature_EmptyValueButTamperedAmount_ReturnsFalse()
    {
        var query = Callback("vnp_Amount=23000000&vnp_ResponseCode=00&vnp_TxnRef=BK1");
        query[0] = KeyValuePair.Create<string, string?>("vnp_Amount", "100");

        Library().VerifySignature(query).Should().BeFalse();
    }

    [Fact]
    public void Encode_TildeAndPunctuation_FollowsPhpUrlencode() =>
        VnPayLibrary.Encode("a~b!c*d(e)f g").Should().Be("a%7Eb%21c%2Ad%28e%29f+g");

    [Fact]
    public void TryParseVietnamTime_ValidDate_ReturnsUtc() =>
        VnPayLibrary.TryParseVietnamTime("20210801153333").Should().Be(new DateTime(2021, 8, 1, 8, 33, 33, DateTimeKind.Utc));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2021-08-01")]
    [InlineData("20211301153333")]
    public void TryParseVietnamTime_Invalid_ReturnsNull(string? value) =>
        VnPayLibrary.TryParseVietnamTime(value).Should().BeNull();
}
