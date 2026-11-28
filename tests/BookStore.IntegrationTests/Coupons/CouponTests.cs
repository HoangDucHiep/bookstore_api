using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Carts;
using BookStore.Application.Catalog.Authors;
using BookStore.Application.Catalog.Books;
using BookStore.Application.Catalog.Categories;
using BookStore.Application.Catalog.Publishers;
using BookStore.Application.Common.Models;
using BookStore.Application.Coupons;
using BookStore.Domain.Coupons;
using BookStore.IntegrationTests.Catalog;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Coupons;

[Collection(PostgresCollection.Name)]
public class CouponTests(PostgresFixture postgres) : CatalogApiTestBase(postgres)
{
    private const string AdminUrl = "/api/v1/admin/coupons";
    private const string ValidateUrl = "/api/v1/coupons/validate";
    private const string CartUrl = "/api/v1/cart";
    private const string CartItemsUrl = "/api/v1/cart/items";
    private const string CustomerEmail = "customer@example.com";

    private CouponRequest Request(
        string code = "SALE10", CouponType type = CouponType.Percent, decimal value = 10, decimal minOrder = 0,
        decimal? max = null, int? usageLimit = null, int perUserLimit = 0, bool isActive = true,
        TimeSpan? startsIn = null, TimeSpan? expiresIn = null)
    {
        var now = DateTimeOffset.UtcNow;
        return new CouponRequest(
            code, type, value, minOrder, max, usageLimit, perUserLimit,
            now + (startsIn ?? TimeSpan.FromDays(-1)), now + (expiresIn ?? TimeSpan.FromDays(30)), isActive);
    }

    private async Task<CouponResponse> CreateCouponAsync(string adminToken, CouponRequest request)
    {
        var response = await SendAsync(HttpMethod.Post, AdminUrl, adminToken, request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<CouponResponse>())!;
    }

    private async Task<T> CreateCatalogEntityAsync<T>(string url, string adminToken, object body)
    {
        var response = await SendAsync(HttpMethod.Post, url, adminToken, body);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    /// <summary>Tạo các sách (giá, tồn kho) và đưa vào giỏ của customer; trả id sách theo thứ tự.</summary>
    private async Task<List<Guid>> FillCartAsync(string adminToken, string customerToken, params (decimal Price, int Quantity)[] lines)
    {
        var category = await CreateCatalogEntityAsync<CategoryResponse>("/api/v1/admin/categories", adminToken, new CategoryRequest("Văn học"));
        var publisher = await CreateCatalogEntityAsync<PublisherResponse>("/api/v1/admin/publishers", adminToken, new PublisherRequest("NXB Trẻ"));
        var author = await CreateCatalogEntityAsync<AuthorResponse>("/api/v1/admin/authors", adminToken, new AuthorRequest("Nguyễn Nhật Ánh"));

        var ids = new List<Guid>();
        for (var i = 0; i < lines.Length; i++)
        {
            var book = await CreateCatalogEntityAsync<BookDetailResponse>(
                "/api/v1/admin/books", adminToken,
                new BookRequest($"Sách {i}", null, null, "Mô tả", lines[i].Price, null, 50, 2020, 200,
                    category.Id, publisher.Id, [author.Id], false));
            (await SendAsync(HttpMethod.Post, CartItemsUrl, customerToken, new AddCartItemRequest(book.Id, lines[i].Quantity)))
                .StatusCode.Should().Be(HttpStatusCode.OK);
            ids.Add(book.Id);
        }

        return ids;
    }

    private async Task<CouponPreviewResponse> ValidateAsync(string customerToken, string code)
    {
        var response = await SendAsync(HttpMethod.Post, ValidateUrl, customerToken, new ValidateCouponRequest(code));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<CouponPreviewResponse>())!;
    }

    private Task<Guid> CustomerIdAsync() =>
        Db.Users.AsNoTracking().Where(u => u.Email == CustomerEmail).Select(u => u.Id).SingleAsync();

    [Fact]
    public async Task AdminEndpoints_WithoutToken_Return401()
    {
        var id = Guid.NewGuid();
        (await SendAsync(HttpMethod.Get, AdminUrl)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Get, $"{AdminUrl}/{id}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Post, AdminUrl, body: Request())).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{id}", body: Request())).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{id}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Post, ValidateUrl, body: new ValidateCouponRequest("X"))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoints_AsCustomer_Return403()
    {
        var customer = await SignUpCustomerAsync();
        var id = Guid.NewGuid();

        (await SendAsync(HttpMethod.Get, AdminUrl, customer)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Get, $"{AdminUrl}/{id}", customer)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Post, AdminUrl, customer, Request())).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{id}", customer, Request())).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{id}", customer)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Create_AsAdmin_Returns201WithLocationAndNormalizedCode()
    {
        var admin = await LoginAsAdminAsync();

        var response = await SendAsync(HttpMethod.Post, AdminUrl, admin, Request(code: "  sale10 "));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await response.Content.ReadFromJsonAsync<CouponResponse>())!;
        created.Code.Should().Be("SALE10");
        created.UsedCount.Should().Be(0);
        response.Headers.Location!.ToString().Should().EndWith($"{AdminUrl}/{created.Id}");

        var fetched = await SendAsync(HttpMethod.Get, response.Headers.Location.ToString(), admin);
        fetched.StatusCode.Should().Be(HttpStatusCode.OK);
        (await fetched.Content.ReadFromJsonAsync<CouponResponse>())!.Id.Should().Be(created.Id);

        // Index duy nhất nằm trên giá trị đã chuẩn hóa.
        (await Db.Coupons.AsNoTracking().SingleAsync(c => c.Id == created.Id)).Code.Should().Be("SALE10");
    }

    [Fact]
    public async Task Create_TypeIsSerializedAsString()
    {
        var admin = await LoginAsAdminAsync();

        var response = await SendAsync(HttpMethod.Post, AdminUrl, admin, Request(code: "FIX50", type: CouponType.FixedAmount, value: 50_000));

        (await response.Content.ReadAsStringAsync()).Should().Contain("\"type\":\"FixedAmount\"");
    }

    [Theory]
    [InlineData("SALE10")]
    [InlineData("sale10")]
    [InlineData(" Sale10 ")]
    public async Task Create_DuplicateCodeIncludingCaseVariant_Returns409(string secondCode)
    {
        var admin = await LoginAsAdminAsync();
        await CreateCouponAsync(admin, Request(code: "SALE10"));

        var response = await SendAsync(HttpMethod.Post, AdminUrl, admin, Request(code: secondCode));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Create_InvalidRequest_Returns400()
    {
        var admin = await LoginAsAdminAsync();

        (await SendAsync(HttpMethod.Post, AdminUrl, admin, Request(code: "x"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync(HttpMethod.Post, AdminUrl, admin, Request(value: 150))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync(HttpMethod.Post, AdminUrl, admin, Request(type: CouponType.FixedAmount, value: 1000, max: 500)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync(HttpMethod.Post, AdminUrl, admin, Request(expiresIn: TimeSpan.FromDays(-5))))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task List_ReturnsPagedResultAndFiltersByCode()
    {
        var admin = await LoginAsAdminAsync();
        await CreateCouponAsync(admin, Request(code: "ALPHA"));
        await CreateCouponAsync(admin, Request(code: "BETA"));
        await CreateCouponAsync(admin, Request(code: "GAMMA"));

        var page = (await (await SendAsync(HttpMethod.Get, $"{AdminUrl}?page=1&pageSize=2", admin))
            .Content.ReadFromJsonAsync<PagedResult<CouponResponse>>())!;
        page.Items.Should().HaveCount(2);
        page.TotalCount.Should().Be(3);
        page.TotalPages.Should().Be(2);

        var filtered = (await (await SendAsync(HttpMethod.Get, $"{AdminUrl}?search=bet", admin))
            .Content.ReadFromJsonAsync<PagedResult<CouponResponse>>())!;
        filtered.Items.Should().ContainSingle().Which.Code.Should().Be("BETA");

        (await SendAsync(HttpMethod.Get, $"{AdminUrl}?pageSize=101", admin)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Update_AsAdmin_ChangesFieldsAndNormalizesCode()
    {
        var admin = await LoginAsAdminAsync();
        var created = await CreateCouponAsync(admin, Request(code: "OLDCODE"));

        var response = await SendAsync(HttpMethod.Put, $"{AdminUrl}/{created.Id}", admin,
            Request(code: "newcode", value: 20, minOrder: 100_000, isActive: false));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = (await response.Content.ReadFromJsonAsync<CouponResponse>())!;
        updated.Code.Should().Be("NEWCODE");
        updated.Value.Should().Be(20);
        updated.MinOrderAmount.Should().Be(100_000);
        updated.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Update_ToCodeOfAnotherCoupon_Returns409()
    {
        var admin = await LoginAsAdminAsync();
        await CreateCouponAsync(admin, Request(code: "FIRST"));
        var second = await CreateCouponAsync(admin, Request(code: "SECOND"));

        var response = await SendAsync(HttpMethod.Put, $"{AdminUrl}/{second.Id}", admin, Request(code: "first"));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Update_UnknownId_Returns404()
    {
        var admin = await LoginAsAdminAsync();

        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{Guid.NewGuid()}", admin, Request())).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Update_UsageLimitBelowUsedCount_Returns422()
    {
        var admin = await LoginAsAdminAsync();
        var created = await CreateCouponAsync(admin, Request(usageLimit: 10));
        await Db.Coupons.ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedCount, 5));

        var response = await SendAsync(HttpMethod.Put, $"{AdminUrl}/{created.Id}", admin, Request(usageLimit: 3));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Update_CodeOrTypeOfCouponWithUsages_Returns409ButOtherFieldsAreEditable()
    {
        var admin = await LoginAsAdminAsync();
        await SignUpCustomerAsync();
        var created = await CreateCouponAsync(admin, Request(code: "USED"));
        Db.CouponUsages.Add(CouponUsage.Create(created.Id, await CustomerIdAsync(), null, 10_000, DateTime.UtcNow));
        await Db.SaveChangesAsync();

        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{created.Id}", admin, Request(code: "RENAMED")))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{created.Id}", admin, Request(code: "USED", type: CouponType.FixedAmount, value: 5_000)))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await SendAsync(HttpMethod.Put, $"{AdminUrl}/{created.Id}", admin, Request(code: "used", value: 15, isActive: false)))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Delete_SoftDeletesCouponAndKeepsUsageHistory()
    {
        var admin = await LoginAsAdminAsync();
        var customer = await SignUpCustomerAsync();
        var created = await CreateCouponAsync(admin, Request(code: "GONE"));
        Db.CouponUsages.Add(CouponUsage.Create(created.Id, await CustomerIdAsync(), null, 10_000, DateTime.UtcNow));
        await Db.SaveChangesAsync();

        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{created.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await SendAsync(HttpMethod.Get, $"{AdminUrl}/{created.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Delete, $"{AdminUrl}/{created.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ValidateAsync(customer, "GONE")).Reason.Should().Be(CouponRejectionReasons.NotFound);
        (await Db.Coupons.IgnoreQueryFilters().AsNoTracking().SingleAsync(c => c.Id == created.Id)).IsDeleted.Should().BeTrue();
        (await Db.CouponUsages.CountAsync(u => u.CouponId == created.Id)).Should().Be(1);

        // Mã của coupon đã xóa mềm được tạo lại.
        await CreateCouponAsync(admin, Request(code: "GONE"));
    }

    [Theory]
    [InlineData("SALE10")]
    [InlineData("sale10")]
    [InlineData("  Sale10  ")]
    public async Task Validate_AnyCaseOfCode_MatchesAndReturnsDiscount(string typed)
    {
        var admin = await LoginAsAdminAsync();
        var customer = await SignUpCustomerAsync();
        await CreateCouponAsync(admin, Request(code: "SALE10", value: 10));
        await FillCartAsync(admin, customer, (100_000, 2));

        var preview = await ValidateAsync(customer, typed);

        preview.IsValid.Should().BeTrue();
        preview.CouponCode.Should().Be("SALE10");
        preview.Discount.Should().Be(20_000);
        preview.TotalAfterDiscount.Should().Be(180_000);
        preview.Reason.Should().BeNull();
    }

    [Fact]
    public async Task Validate_PercentRoundsDownAndRespectsCap_FixedNeverExceedsSubtotal()
    {
        var admin = await LoginAsAdminAsync();
        var customer = await SignUpCustomerAsync();
        await CreateCouponAsync(admin, Request(code: "ROUND", value: 15));
        await CreateCouponAsync(admin, Request(code: "CAPPED", value: 50, max: 30_000));
        await CreateCouponAsync(admin, Request(code: "BIGFIX", type: CouponType.FixedAmount, value: 900_000));
        await FillCartAsync(admin, customer, (33_333, 3)); // subtotal 99_999

        (await ValidateAsync(customer, "ROUND")).Discount.Should().Be(14_999); // 14_999.85
        (await ValidateAsync(customer, "CAPPED")).Discount.Should().Be(30_000);
        var fixedPreview = await ValidateAsync(customer, "BIGFIX");
        fixedPreview.Discount.Should().Be(99_999);
        fixedPreview.TotalAfterDiscount.Should().Be(0);
    }

    [Fact]
    public async Task Validate_UnknownCode_ReturnsNotFoundReason()
    {
        var customer = await SignUpCustomerAsync();

        var preview = await ValidateAsync(customer, "NOPE");

        preview.IsValid.Should().BeFalse();
        preview.Reason.Should().Be(CouponRejectionReasons.NotFound);
        preview.Message.Should().NotBeNullOrWhiteSpace();
        preview.Discount.Should().Be(0);
    }

    [Fact]
    public async Task Validate_EmptyCode_Returns400()
    {
        var customer = await SignUpCustomerAsync();

        (await SendAsync(HttpMethod.Post, ValidateUrl, customer, new ValidateCouponRequest(""))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Validate_FailureReasons_AreReportedPrecisely()
    {
        var admin = await LoginAsAdminAsync();
        var customer = await SignUpCustomerAsync();
        await FillCartAsync(admin, customer, (100_000, 1));

        await CreateCouponAsync(admin, Request(code: "OFF", isActive: false));
        await CreateCouponAsync(admin, Request(code: "SOON", startsIn: TimeSpan.FromDays(1), expiresIn: TimeSpan.FromDays(5)));
        await CreateCouponAsync(admin, Request(code: "OLD", startsIn: TimeSpan.FromDays(-10), expiresIn: TimeSpan.FromDays(-1)));
        await CreateCouponAsync(admin, Request(code: "FULL", usageLimit: 3));
        await CreateCouponAsync(admin, Request(code: "BIGORDER", minOrder: 500_000));
        await Db.Coupons.Where(c => c.Code == "FULL").ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedCount, 3));

        (await ValidateAsync(customer, "OFF")).Reason.Should().Be(CouponRejectionReasons.Inactive);
        (await ValidateAsync(customer, "SOON")).Reason.Should().Be(CouponRejectionReasons.NotStarted);
        (await ValidateAsync(customer, "OLD")).Reason.Should().Be(CouponRejectionReasons.Expired);
        (await ValidateAsync(customer, "FULL")).Reason.Should().Be(CouponRejectionReasons.UsageLimitReached);
        var below = await ValidateAsync(customer, "BIGORDER");
        below.Reason.Should().Be(CouponRejectionReasons.BelowMinOrderAmount);
        below.IsValid.Should().BeFalse();
        below.TotalAfterDiscount.Should().Be(100_000);
    }

    [Fact]
    public async Task Validate_PerUserLimit_CountsOnlyTheCallersUsages()
    {
        var admin = await LoginAsAdminAsync();
        var customer = await SignUpCustomerAsync();
        var other = await SignUpCustomerAsync("other@example.com");
        var coupon = await CreateCouponAsync(admin, Request(code: "ONCE", perUserLimit: 1));
        await FillCartAsync(admin, customer, (100_000, 1));

        var otherId = await Db.Users.AsNoTracking().Where(u => u.Email == "other@example.com").Select(u => u.Id).SingleAsync();
        Db.CouponUsages.Add(CouponUsage.Create(coupon.Id, otherId, null, 10_000, DateTime.UtcNow));
        await Db.SaveChangesAsync();

        (await ValidateAsync(customer, "ONCE")).IsValid.Should().BeTrue();
        (await ValidateAsync(other, "ONCE")).Reason.Should().Be(CouponRejectionReasons.PerUserLimitReached);

        Db.CouponUsages.Add(CouponUsage.Create(coupon.Id, await CustomerIdAsync(), null, 10_000, DateTime.UtcNow));
        await Db.SaveChangesAsync();
        (await ValidateAsync(customer, "ONCE")).Reason.Should().Be(CouponRejectionReasons.PerUserLimitReached);
    }

    [Fact]
    public async Task Validate_DoesNotConsumeTheCoupon()
    {
        var admin = await LoginAsAdminAsync();
        var customer = await SignUpCustomerAsync();
        var coupon = await CreateCouponAsync(admin, Request(code: "PREVIEW", usageLimit: 1, perUserLimit: 1));
        await FillCartAsync(admin, customer, (100_000, 1));

        await ValidateAsync(customer, "PREVIEW");
        await ValidateAsync(customer, "PREVIEW");
        await SendAsync(HttpMethod.Get, $"{CartUrl}?couponCode=PREVIEW", customer);

        (await Db.Coupons.AsNoTracking().SingleAsync(c => c.Id == coupon.Id)).UsedCount.Should().Be(0);
        (await Db.CouponUsages.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Validate_WithEmptyCart_ReturnsEmptyCartReason()
    {
        var admin = await LoginAsAdminAsync();
        var customer = await SignUpCustomerAsync();
        await CreateCouponAsync(admin, Request(code: "MIN", minOrder: 50_000));
        await CreateCouponAsync(admin, Request(code: "NOMIN"));

        foreach (var code in new[] { "MIN", "NOMIN" })
        {
            var preview = await ValidateAsync(customer, code);
            preview.IsValid.Should().BeFalse();
            preview.Reason.Should().Be(CouponRejectionReasons.EmptyCart);
            preview.Message.Should().NotBeNullOrWhiteSpace();
            preview.Discount.Should().Be(0);
        }
    }

    [Fact]
    public async Task GetCart_WithoutCouponCode_HasNoPreview()
    {
        var admin = await LoginAsAdminAsync();
        var customer = await SignUpCustomerAsync();
        await FillCartAsync(admin, customer, (100_000, 1));

        var cart = (await (await SendAsync(HttpMethod.Get, CartUrl, customer)).Content.ReadFromJsonAsync<CartResponse>())!;

        cart.CouponPreview.Should().BeNull();
        cart.Subtotal.Should().Be(100_000);
    }

    [Fact]
    public async Task GetCart_WithCouponCode_ReturnsPreviewFromServerSubtotal()
    {
        var admin = await LoginAsAdminAsync();
        var customer = await SignUpCustomerAsync();
        await CreateCouponAsync(admin, Request(code: "SALE10", value: 10));
        await FillCartAsync(admin, customer, (100_000, 2), (50_000, 1));

        var cart = (await (await SendAsync(HttpMethod.Get, $"{CartUrl}?couponCode=sale10", customer))
            .Content.ReadFromJsonAsync<CartResponse>())!;

        cart.Subtotal.Should().Be(250_000);
        var preview = cart.CouponPreview!;
        preview.IsValid.Should().BeTrue();
        preview.CouponCode.Should().Be("SALE10");
        preview.Discount.Should().Be(25_000);
        preview.TotalAfterDiscount.Should().Be(225_000);
    }

    [Fact]
    public async Task GetCart_WithUnusableCoupon_ReturnsReasonInsteadOfDiscount()
    {
        var admin = await LoginAsAdminAsync();
        var customer = await SignUpCustomerAsync();
        await CreateCouponAsync(admin, Request(code: "BIGORDER", minOrder: 500_000));
        await FillCartAsync(admin, customer, (100_000, 1));

        var cart = (await (await SendAsync(HttpMethod.Get, $"{CartUrl}?couponCode=BIGORDER", customer))
            .Content.ReadFromJsonAsync<CartResponse>())!;

        cart.CouponPreview!.IsValid.Should().BeFalse();
        cart.CouponPreview.Reason.Should().Be(CouponRejectionReasons.BelowMinOrderAmount);
        cart.CouponPreview.TotalAfterDiscount.Should().Be(100_000);
    }

    [Fact]
    public async Task GetCart_PreviewExcludesInvalidItemsFromSubtotal()
    {
        var admin = await LoginAsAdminAsync();
        var customer = await SignUpCustomerAsync();
        await CreateCouponAsync(admin, Request(code: "SALE10", value: 10, minOrder: 150_000));
        var books = await FillCartAsync(admin, customer, (100_000, 1), (200_000, 1));

        // Sách thứ hai ngừng bán nên bị loại khỏi tạm tính: subtotal còn 100_000 < MinOrderAmount.
        await Db.Books.Where(b => b.Id == books[1]).ExecuteUpdateAsync(s => s.SetProperty(b => b.IsDiscontinued, true));

        var cart = (await (await SendAsync(HttpMethod.Get, $"{CartUrl}?couponCode=SALE10", customer))
            .Content.ReadFromJsonAsync<CartResponse>())!;

        cart.HasInvalidItems.Should().BeTrue();
        cart.Subtotal.Should().Be(100_000);
        cart.CouponPreview!.Reason.Should().Be(CouponRejectionReasons.BelowMinOrderAmount);
        cart.CouponPreview.Discount.Should().Be(0);
    }

    [Fact]
    public async Task GetCart_AllItemsInvalid_PreviewReturnsEmptyCart()
    {
        var admin = await LoginAsAdminAsync();
        var customer = await SignUpCustomerAsync();
        await CreateCouponAsync(admin, Request(code: "SALE10"));
        var books = await FillCartAsync(admin, customer, (100_000, 1));
        await Db.Books.Where(b => b.Id == books[0]).ExecuteUpdateAsync(s => s.SetProperty(b => b.IsDiscontinued, true));

        var cart = (await (await SendAsync(HttpMethod.Get, $"{CartUrl}?couponCode=SALE10", customer))
            .Content.ReadFromJsonAsync<CartResponse>())!;

        cart.Subtotal.Should().Be(0);
        cart.CouponPreview!.IsValid.Should().BeFalse();
        cart.CouponPreview.Reason.Should().Be(CouponRejectionReasons.EmptyCart);
    }

    [Fact]
    public async Task GetCart_BlankCouponCode_IsTreatedAsNoCoupon()
    {
        var customer = await SignUpCustomerAsync();

        var cart = (await (await SendAsync(HttpMethod.Get, $"{CartUrl}?couponCode=%20", customer))
            .Content.ReadFromJsonAsync<CartResponse>())!;

        cart.CouponPreview.Should().BeNull();
    }
}
