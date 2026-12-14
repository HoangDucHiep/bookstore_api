using System.Security.Cryptography;
using System.Text;
using BookStore.Application.Payments;
using BookStore.Infrastructure.VnPay;
using FluentAssertions;

namespace BookStore.UnitTests.Payments;

/// <summary>
/// Nguồn dữ liệu mẫu: trang tài liệu VNPay (thanh-toan-pay/pay.html) cho TmnCode DEMOV210, vnp_CreateDate=20210801153333,
/// IP 127.0.0.1, Locale vn, OrderType other. Tài liệu KHÔNG công bố HashSecret nên không có chữ ký chuẩn để so sánh; test dùng
/// "test vector" HMAC-SHA512 tính độc lập (Python hmac/hashlib trên chuỗi đã sắp xếp), được dán nguyên dạng bên dưới,
/// và một bản tính lại độc lập ngay trong test bằng HMACSHA512 trên chuỗi viết tay.
/// </summary>
public class VnPayLibraryTests
{
    private const string Secret = "TESTSECRETKEY";
    private const string TxnRef = "BK202611280001";

    private static readonly DateTime Created = new(2021, 8, 1, 8, 33, 33, DateTimeKind.Utc); // 15:33:33 giờ VN
    private static readonly DateTime Expires = Created.AddMinutes(15);

    // Chuỗi đã ký, viết tay theo quy tắc tài liệu: tên tăng dần (ordinal), value URL-encode kiểu urlencode (khoảng trắng = '+').
    private const string ExpectedSignData =
        "vnp_Amount=180600000&vnp_Command=pay&vnp_CreateDate=20210801153333&vnp_CurrCode=VND&vnp_ExpireDate=20210801154833"
        + "&vnp_IpAddr=127.0.0.1&vnp_Locale=vn&vnp_OrderInfo=Thanh+toan+don+hang+BK202611280001&vnp_OrderType=other"
        + "&vnp_ReturnUrl=https%3A%2F%2Flocalhost%3A5001%2Fapi%2Fv1%2Fpayments%2Fvnpay%2Freturn&vnp_TmnCode=DEMOV210"
        + "&vnp_TxnRef=BK202611280001&vnp_Version=2.1.0";

    // HMAC-SHA512(TESTSECRETKEY, ExpectedSignData) tính bằng Python, độc lập với mã đang test.
    private const string ExpectedHash =
        "dc37747e798ecd8c6a95330c59a2cd13e9a535ade18d14b1e7333b057f072ba6d52332280266bafd1008bc5b31cd791027432e3c0750b5ebed6a1bad59c9968b";

    private static VnPayOptions Options() => new()
    {
        TmnCode = "DEMOV210",
        HashSecret = Secret,
        BaseUrl = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html",
        ReturnUrl = "https://localhost:5001/api/v1/payments/vnpay/return",
    };

    private static VnPayPaymentUrlRequest Request(
        string txnRef = TxnRef, decimal amount = 1_806_000m, string orderInfo = "Thanh toan don hang BK202611280001",
        DateTime? created = null, DateTime? expires = null, string ip = "127.0.0.1") =>
        new(txnRef, amount, orderInfo, ip, created ?? Created, expires ?? Expires);

    private static string Build(VnPayPaymentUrlRequest request) => new VnPayLibrary(Options()).CreatePaymentUrl(request);

    private static List<KeyValuePair<string, string>> Query(string url) =>
        url[(url.IndexOf('?') + 1)..].Split('&')
            .Select(p => p.Split('=', 2)).Select(p => KeyValuePair.Create(p[0], p[1])).ToList();

    private static string HmacHex(string data, string secret = Secret) =>
        Convert.ToHexStringLower(HMACSHA512.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(data)));

    [Fact]
    public void CreatePaymentUrl_DocumentationSampleData_ProducesExpectedSignDataAndSignature()
    {
        var url = Build(Request());

        url.Should().Be(
            $"https://sandbox.vnpayment.vn/paymentv2/vpcpay.html?{ExpectedSignData}&vnp_SecureHash={ExpectedHash}");
        // Vector dán cứng phải khớp bản tính lại độc lập trong test.
        HmacHex(ExpectedSignData).Should().Be(ExpectedHash);
    }

    [Fact]
    public void CreatePaymentUrl_Parameters_AreSortedAscendingOrdinalWithSecureHashLastAndNoHashType()
    {
        var keys = Query(Build(Request())).Select(p => p.Key).ToList();

        keys.Last().Should().Be("vnp_SecureHash");
        var signedKeys = keys.SkipLast(1).ToList();
        signedKeys.Should().BeInAscendingOrder(StringComparer.Ordinal);
        signedKeys.Should().NotContain("vnp_SecureHashType");
        signedKeys.Should().Contain(["vnp_Amount", "vnp_Command", "vnp_CreateDate", "vnp_CurrCode", "vnp_ExpireDate", "vnp_IpAddr",
            "vnp_Locale", "vnp_OrderInfo", "vnp_OrderType", "vnp_ReturnUrl", "vnp_TmnCode", "vnp_TxnRef", "vnp_Version"]);
    }

    [Fact]
    public void VerifySignature_KeysWhoseOrdinalAndCultureOrderDiffer_UsesOrdinalOrder()
    {
        // Ordinal: vnp_B < vnp_Z < vnp_a < vnp_a_b < vnp_ab ('_' = 0x5F đứng trước 'b' = 0x62). Culture: a < a_b < ab và B đứng cạnh b.
        const string ordinalSignData = "vnp_B=1&vnp_Z=2&vnp_a=3&vnp_a_b=4&vnp_ab=5";
        var signature = HmacHex(ordinalSignData);

        var shuffled = new List<KeyValuePair<string, string?>>
        {
            new("vnp_ab", "5"), new("vnp_a", "3"), new("vnp_SecureHash", signature), new("vnp_Z", "2"),
            new("vnp_a_b", "4"), new("vnp_B", "1"),
        };

        new VnPayLibrary(Options()).VerifySignature(shuffled).Should().BeTrue();
    }

    [Fact]
    public void ToVnPayAmount_Vnd_IsMultipliedBy100AsInteger()
    {
        VnPayLibrary.ToVnPayAmount(10_000m).Should().Be("1000000"); // ví dụ trong tài liệu
        VnPayLibrary.ToVnPayAmount(1_806_000m).Should().Be("180600000");
        VnPayLibrary.ToVnPayAmount(1m).Should().Be("100");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5000")]
    [InlineData("1000.5")]
    [InlineData("10000000000")] // 11 chữ số trước khi nhân -> 13 chữ số, vượt Numeric(12)
    public void ToVnPayAmount_InvalidAmount_Throws(string amount)
    {
        var act = () => VnPayLibrary.ToVnPayAmount(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ToVnPayAmount_MaxTwelveDigits_IsAccepted() =>
        VnPayLibrary.ToVnPayAmount(9_999_999_999m).Should().Be("999999999900");

    [Theory]
    [InlineData(2021, 8, 1, 8, 33, 33, "20210801153333")]   // ví dụ tài liệu: 15:33:33 GMT+7
    [InlineData(2026, 11, 28, 16, 59, 59, "20261128235959")]  // sát nửa đêm giờ VN, vẫn cùng ngày
    [InlineData(2026, 11, 28, 17, 0, 0, "20261129000000")]    // qua nửa đêm giờ VN: sang ngày hôm sau
    [InlineData(2026, 12, 31, 17, 30, 0, "20270101003000")]   // qua ranh giới năm
    [InlineData(2028, 2, 28, 18, 0, 0, "20280229010000")]     // năm nhuận
    public void FormatVietnamTime_UtcInstant_IsUtcPlus7(int y, int mo, int d, int h, int mi, int s, string expected) =>
        VnPayLibrary.FormatVietnamTime(new DateTime(y, mo, d, h, mi, s, DateTimeKind.Utc)).Should().Be(expected);

    [Fact]
    public void CreatePaymentUrl_ExpireDate_IsFormattedFromGivenExpiryInVietnamTime()
    {
        var expires = new DateTime(2026, 11, 28, 16, 55, 0, DateTimeKind.Utc);

        var query = Query(Build(Request(created: expires.AddMinutes(-15), expires: expires)));

        query.Single(p => p.Key == "vnp_ExpireDate").Value.Should().Be("20261128235500");
        query.Single(p => p.Key == "vnp_CreateDate").Value.Should().Be("20261128234000");
    }

    [Theory]
    [InlineData("Thanh toán đơn hàng BK-0001", "Thanh toan don hang BK 0001")]
    [InlineData("ĐƠN HÀNG của Nguyễn Văn Ánh", "DON HANG cua Nguyen Van Anh")]
    [InlineData("a&b=c?d#e%f+g\"h<i>", "a b c d e f g h i")]
    [InlineData("  nhiều   khoảng   trắng  ", "nhieu khoang trang")]
    public void SanitizeOrderInfo_DiacriticsAndSpecialCharacters_AreRemoved(string input, string expected) =>
        VnPayLibrary.SanitizeOrderInfo(input).Should().Be(expected);

    [Fact]
    public void SanitizeOrderInfo_TooLong_IsTruncatedTo255()
    {
        var result = VnPayLibrary.SanitizeOrderInfo(new string('a', 400));

        result.Should().HaveLength(255);
    }

    [Fact]
    public void CreatePaymentUrl_OrderInfoWithDiacritics_IsSignedAndEncodedWithoutDiacritics()
    {
        var url = Build(Request(orderInfo: "Thanh toán đơn hàng & quà"));

        var info = Query(url).Single(p => p.Key == "vnp_OrderInfo").Value;
        info.Should().Be("Thanh+toan+don+hang+qua");
        new VnPayLibrary(Options()).VerifySignature(Query(url).Select(p => KeyValuePair.Create(p.Key, (string?)Uri.UnescapeDataString(p.Value.Replace('+', ' ')))))
            .Should().BeTrue();
    }

    [Fact]
    public void CreatePaymentUrl_SameInputs_SameOutput() =>
        Build(Request()).Should().Be(Build(Request()));

    [Fact]
    public void CreatePaymentUrl_DifferentTxnRef_DifferentUrlAndSignature()
    {
        var a = Build(Request(txnRef: "BK202611280001AAA111"));
        var b = Build(Request(txnRef: "BK202611280001BBB222"));

        a.Should().NotBe(b);
        Query(a).Single(p => p.Key == "vnp_SecureHash").Value
            .Should().NotBe(Query(b).Single(p => p.Key == "vnp_SecureHash").Value);
    }

    [Fact]
    public void CreatePaymentUrl_DifferentSecret_DifferentSignature()
    {
        var other = Options();
        other.HashSecret = "ANOTHERSECRET";

        new VnPayLibrary(other).CreatePaymentUrl(Request()).Should().NotBe(Build(Request()));
    }

    [Fact]
    public void CreatePaymentUrl_NeverContainsTheHashSecret() =>
        Build(Request()).Should().NotContain(Secret);

    [Theory]
    [InlineData("")]
    [InlineData("BK-0001")]
    [InlineData("BK 0001")]
    public void CreatePaymentUrl_InvalidTxnRef_Throws(string txnRef)
    {
        var act = () => Build(Request(txnRef: txnRef));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CreatePaymentUrl_TxnRefOver100Chars_Throws()
    {
        var act = () => Build(Request(txnRef: new string('A', 101)));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CreatePaymentUrl_ExpiryNotAfterCreation_Throws()
    {
        var act = () => Build(Request(expires: Created));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CreatePaymentUrl_OrderInfoWithOnlySpecialCharacters_Throws()
    {
        var act = () => Build(Request(orderInfo: "&&&"));

        act.Should().Throw<ArgumentException>();
    }

    // ---- Verify ----

    private static List<KeyValuePair<string, string?>> SignedParams(string? extraKey = null)
    {
        var parameters = new List<KeyValuePair<string, string?>>
        {
            new("vnp_Amount", "180600000"), new("vnp_TxnRef", TxnRef), new("vnp_ResponseCode", "00"),
            new("vnp_OrderInfo", "Thanh toan don hang BK202611280001"), new("vnp_BankCode", "NCB"),
        };
        if (extraKey is not null)
            parameters.Add(new(extraKey, "SHA512"));
        // Chữ ký trên chuỗi viết tay (không gồm vnp_SecureHash/vnp_SecureHashType), tính độc lập với thư viện.
        var hash = HmacHex("vnp_Amount=180600000&vnp_BankCode=NCB&vnp_OrderInfo=Thanh+toan+don+hang+BK202611280001"
                           + "&vnp_ResponseCode=00&vnp_TxnRef=BK202611280001");
        parameters.Add(new("vnp_SecureHash", hash));
        return parameters;
    }

    [Fact]
    public void VerifySignature_CorrectSignature_ReturnsTrue() =>
        new VnPayLibrary(Options()).VerifySignature(SignedParams()).Should().BeTrue();

    [Fact]
    public void VerifySignature_UppercaseHexSignature_ReturnsTrue()
    {
        var parameters = SignedParams();
        var index = parameters.FindIndex(p => p.Key == "vnp_SecureHash");
        parameters[index] = new("vnp_SecureHash", parameters[index].Value!.ToUpperInvariant());

        new VnPayLibrary(Options()).VerifySignature(parameters).Should().BeTrue();
    }

    [Fact]
    public void VerifySignature_ExtraSecureHashType_IsIgnoredAndStillVerifies() =>
        new VnPayLibrary(Options()).VerifySignature(SignedParams("vnp_SecureHashType")).Should().BeTrue();

    [Fact]
    public void VerifySignature_NonVnpParameters_AreIgnored()
    {
        var parameters = SignedParams();
        parameters.Add(new("utm_source", "x"));

        new VnPayLibrary(Options()).VerifySignature(parameters).Should().BeTrue();
    }

    [Fact]
    public void VerifySignature_TamperedAmount_ReturnsFalse()
    {
        var parameters = SignedParams();
        var index = parameters.FindIndex(p => p.Key == "vnp_Amount");
        parameters[index] = new("vnp_Amount", "100");

        new VnPayLibrary(Options()).VerifySignature(parameters).Should().BeFalse();
    }

    [Fact]
    public void VerifySignature_ExtraSignedParameter_ReturnsFalse()
    {
        var parameters = SignedParams();
        parameters.Add(new("vnp_Extra", "1"));

        new VnPayLibrary(Options()).VerifySignature(parameters).Should().BeFalse();
    }

    [Fact]
    public void VerifySignature_TamperedSignature_ReturnsFalse()
    {
        var parameters = SignedParams();
        var index = parameters.FindIndex(p => p.Key == "vnp_SecureHash");
        var hash = parameters[index].Value!;
        parameters[index] = new("vnp_SecureHash", (hash[0] == '0' ? '1' : '0') + hash[1..]);

        new VnPayLibrary(Options()).VerifySignature(parameters).Should().BeFalse();
    }

    [Fact]
    public void VerifySignature_TruncatedSignature_ReturnsFalse()
    {
        var parameters = SignedParams();
        var index = parameters.FindIndex(p => p.Key == "vnp_SecureHash");
        parameters[index] = new("vnp_SecureHash", parameters[index].Value![..64]);

        new VnPayLibrary(Options()).VerifySignature(parameters).Should().BeFalse();
    }

    [Fact]
    public void VerifySignature_MissingSignature_ReturnsFalse()
    {
        var parameters = SignedParams().Where(p => p.Key != "vnp_SecureHash").ToList();

        new VnPayLibrary(Options()).VerifySignature(parameters).Should().BeFalse();
    }

    [Fact]
    public void VerifySignature_EmptySignature_ReturnsFalse()
    {
        var parameters = SignedParams().Where(p => p.Key != "vnp_SecureHash").ToList();
        parameters.Add(new("vnp_SecureHash", ""));

        new VnPayLibrary(Options()).VerifySignature(parameters).Should().BeFalse();
    }

    [Fact]
    public void VerifySignature_DuplicateParameter_ReturnsFalse()
    {
        var parameters = SignedParams();
        parameters.Add(new("vnp_Amount", "180600000"));

        new VnPayLibrary(Options()).VerifySignature(parameters).Should().BeFalse();
    }

    [Fact]
    public void VerifySignature_SignedWithAnotherSecret_ReturnsFalse()
    {
        var other = Options();
        other.HashSecret = "ANOTHERSECRET";

        new VnPayLibrary(other).VerifySignature(SignedParams()).Should().BeFalse();
    }

    [Fact]
    public void VerifySignature_OfUrlJustCreated_RoundTrips()
    {
        var url = Build(Request());
        var parameters = Query(url).Select(p => KeyValuePair.Create(p.Key, (string?)Uri.UnescapeDataString(p.Value.Replace('+', ' '))));

        new VnPayLibrary(Options()).VerifySignature(parameters).Should().BeTrue();
    }

    [Fact]
    public void Encode_UsesUpperCaseHexPlusForSpaceAndUtf8()
    {
        VnPayLibrary.Encode("a b/c:d~é-_.*").Should().Be("a+b%2Fc%3Ad%7E%C3%A9-_.%2A");
    }
}
