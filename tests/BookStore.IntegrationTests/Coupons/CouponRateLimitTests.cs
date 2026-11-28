using System.Net;
using BookStore.Application.Coupons;
using BookStore.IntegrationTests.Catalog;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;

namespace BookStore.IntegrationTests.Coupons;

[Collection(PostgresCollection.Name)]
public class CouponRateLimitTests(PostgresFixture postgres) : CatalogApiTestBase(postgres)
{
    private const string ValidateUrl = "/api/v1/coupons/validate";
    private const string CartUrl = "/api/v1/cart";

    protected override IReadOnlyDictionary<string, string> ExtraSettings => new Dictionary<string, string>(base.ExtraSettings)
    {
        ["RateLimiting:CouponValidatePermitLimit"] = "2",
    };

    private async Task<List<HttpStatusCode>> ValidateTimesAsync(string token, int times)
    {
        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < times; i++)
            codes.Add((await SendAsync(HttpMethod.Post, ValidateUrl, token, new ValidateCouponRequest("GUESS"))).StatusCode);
        return codes;
    }

    [Fact]
    public async Task Validate_ExceedingLimit_Returns429ProblemDetails()
    {
        var customer = await SignUpCustomerAsync();

        var codes = await ValidateTimesAsync(customer, 2);
        var blocked = await SendAsync(HttpMethod.Post, ValidateUrl, customer, new ValidateCouponRequest("GUESS"));

        codes.Should().OnlyContain(c => c == HttpStatusCode.OK);
        blocked.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        blocked.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        using var json = System.Text.Json.JsonDocument.Parse(await blocked.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("status").GetInt32().Should().Be(429);
        json.RootElement.GetProperty("traceId").GetString().Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Validate_LimitIsPerUser()
    {
        var first = await SignUpCustomerAsync();
        var second = await SignUpCustomerAsync("other@example.com");

        await ValidateTimesAsync(first, 3);

        (await ValidateTimesAsync(second, 1)).Should().Equal(HttpStatusCode.OK);
    }

    [Fact]
    public async Task CartWithCouponCode_SharesTheLimitWithValidate()
    {
        var customer = await SignUpCustomerAsync();

        await ValidateTimesAsync(customer, 1);
        (await SendAsync(HttpMethod.Get, $"{CartUrl}?couponCode=GUESS", customer)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await SendAsync(HttpMethod.Get, $"{CartUrl}?couponCode=GUESS", customer)).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await ValidateTimesAsync(customer, 1)).Should().Equal(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task PlainCartGet_IsNeverLimited()
    {
        var customer = await SignUpCustomerAsync();

        for (var i = 0; i < 10; i++)
            (await SendAsync(HttpMethod.Get, CartUrl, customer)).StatusCode.Should().Be(HttpStatusCode.OK);

        // Kể cả khi hạn mức coupon đã cạn, giỏ hàng không kèm mã vẫn xem được.
        await ValidateTimesAsync(customer, 3);
        (await SendAsync(HttpMethod.Get, CartUrl, customer)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await SendAsync(HttpMethod.Get, $"{CartUrl}?couponCode=%20", customer)).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
