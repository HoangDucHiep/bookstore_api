using System.Net;
using BookStore.Api.Security;
using BookStore.Application.Payments;
using BookStore.Domain.Common;
using BookStore.Domain.Orders;
using BookStore.Infrastructure.VnPay;
using FluentAssertions;

namespace BookStore.UnitTests.Payments;

public class VnPayOptionsTests
{
    private static VnPayOptions Valid() => new()
    {
        TmnCode = "DEMOV210",
        HashSecret = "secret-value",
        BaseUrl = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html",
        ReturnUrl = "https://example.com/return",
    };

    private static bool Succeeds(VnPayOptions options) => new VnPayOptionsValidator().Validate(null, options).Succeeded;

    [Fact]
    public void Validate_NothingConfigured_SucceedsAndReportsNotConfigured()
    {
        var options = new VnPayOptions();

        Succeeds(options).Should().BeTrue();
        options.IsConfigured.Should().BeFalse();
    }

    [Fact]
    public void Validate_FullyConfigured_SucceedsAndReportsConfigured()
    {
        Succeeds(Valid()).Should().BeTrue();
        Valid().IsConfigured.Should().BeTrue();
    }

    [Theory]
    [InlineData("TmnCode")]
    [InlineData("HashSecret")]
    [InlineData("BaseUrl")]
    [InlineData("ReturnUrl")]
    public void Validate_PartiallyConfigured_Fails(string missing)
    {
        var options = Valid();
        typeof(VnPayOptions).GetProperty(missing)!.SetValue(options, "");

        Succeeds(options).Should().BeFalse();
        options.IsConfigured.Should().BeFalse();
    }

    [Theory]
    [InlineData("not a url")]
    [InlineData("/relative/path")]
    [InlineData("ftp://sandbox.vnpayment.vn/pay")]
    [InlineData("https://sandbox.vnpayment.vn/pay?x=1")]
    public void Validate_BadBaseUrl_Fails(string baseUrl)
    {
        var options = Valid();
        options.BaseUrl = baseUrl;

        Succeeds(options).Should().BeFalse();
    }

    [Fact]
    public void Validate_RelativeReturnUrl_Fails()
    {
        var options = Valid();
        options.ReturnUrl = "/return";

        Succeeds(options).Should().BeFalse();
    }

    [Fact]
    public void ToString_RedactsHashSecret()
    {
        var text = Valid().ToString();

        text.Should().NotContain("secret-value");
        text.Should().Contain("***");
    }
}
