using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BookStore.Application.Addresses;
using BookStore.Application.Carts;
using BookStore.Application.Catalog.Authors;
using BookStore.Application.Catalog.Books;
using BookStore.Application.Catalog.Categories;
using BookStore.Application.Catalog.Publishers;
using BookStore.Application.Coupons;
using BookStore.Application.Orders;
using BookStore.Domain.Coupons;
using BookStore.IntegrationTests.Catalog;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Orders;

/// <summary>Helper dựng catalog, giỏ, địa chỉ, coupon và gọi checkout cho các test đơn hàng.</summary>
public abstract class CheckoutTestBase(PostgresFixture postgres) : CatalogApiTestBase(postgres)
{
    protected const string CheckoutUrl = "/api/v1/orders";
    protected const string OrdersUrl = "/api/v1/orders";
    private const string CartItemsUrl = "/api/v1/cart/items";

    protected sealed record Customer(string Token, Guid AddressId, string Email);

    private sealed record CatalogRefs(Guid CategoryId, Guid PublisherId, Guid AuthorId);

    private CatalogRefs? _refs;

    private async Task<T> CreateAsync<T>(string url, string adminToken, object body)
    {
        var response = await SendAsync(HttpMethod.Post, url, adminToken, body);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    protected async Task<BookDetailResponse> CreateBookAsync(
        string adminToken, string title = "Dế Mèn Phiêu Lưu Ký", decimal price = 100_000, decimal? discountPrice = null, int stock = 10)
    {
        _refs ??= new CatalogRefs(
            (await CreateAsync<CategoryResponse>("/api/v1/admin/categories", adminToken, new CategoryRequest("Văn học"))).Id,
            (await CreateAsync<PublisherResponse>("/api/v1/admin/publishers", adminToken, new PublisherRequest("NXB Trẻ"))).Id,
            (await CreateAsync<AuthorResponse>("/api/v1/admin/authors", adminToken, new AuthorRequest("Nguyễn Nhật Ánh"))).Id);

        return await CreateAsync<BookDetailResponse>(
            "/api/v1/admin/books", adminToken,
            new BookRequest(title, null, null, "Mô tả", price, discountPrice, stock, 2020, 200,
                _refs.CategoryId, _refs.PublisherId, [_refs.AuthorId], false));
    }

    protected async Task<Customer> NewCustomerAsync(string email)
    {
        var token = await SignUpCustomerAsync(email);
        var response = await SendAsync(HttpMethod.Post, "/api/v1/me/addresses", token,
            new AddressRequest("Nguyễn An", "0901234567", TestLocations.HanoiCode, TestLocations.CauGiayWardCode, "1 Xuân Thủy", true));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var address = (await response.Content.ReadFromJsonAsync<AddressResponse>())!;
        return new Customer(token, address.Id, email);
    }

    protected async Task<List<Customer>> NewCustomersAsync(int count, string prefix = "buyer")
    {
        var customers = new List<Customer>();
        for (var i = 0; i < count; i++)
            customers.Add(await NewCustomerAsync($"{prefix}{i}@example.com"));
        return customers;
    }

    protected async Task AddToCartAsync(Customer customer, Guid bookId, int quantity)
    {
        var response = await SendAsync(HttpMethod.Post, CartItemsUrl, customer.Token, new AddCartItemRequest(bookId, quantity));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    protected async Task<CouponResponse> CreateCouponAsync(
        string adminToken, string code = "SALE10", CouponType type = CouponType.Percent, decimal value = 10,
        decimal minOrder = 0, decimal? max = null, int? usageLimit = null, int perUserLimit = 0,
        bool isActive = true, TimeSpan? expiresIn = null)
    {
        var now = DateTimeOffset.UtcNow;
        return await CreateAsync<CouponResponse>("/api/v1/admin/coupons", adminToken,
            new CouponRequest(code, type, value, minOrder, max, usageLimit, perUserLimit,
                now.AddDays(-1), now + (expiresIn ?? TimeSpan.FromDays(30)), isActive));
    }

    protected Task<HttpResponseMessage> CheckoutAsync(
        Customer customer, string? couponCode = null, string? note = null, string paymentMethod = "COD", Guid? addressId = null) =>
        SendAsync(HttpMethod.Post, CheckoutUrl, customer.Token,
            new { addressId = addressId ?? customer.AddressId, paymentMethod, couponCode, note });

    protected static async Task<OrderResponse> ReadOrderAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<OrderResponse>())!;
    }

    protected static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    protected Task<int> StockOfAsync(Guid bookId) =>
        Db.Books.IgnoreQueryFilters().AsNoTracking().Where(b => b.Id == bookId).Select(b => b.Stock).SingleAsync();

    protected async Task<int> CartItemCountAsync(Customer customer)
    {
        var response = await SendAsync(HttpMethod.Get, "/api/v1/cart", customer.Token);
        return (await response.Content.ReadFromJsonAsync<CartResponse>())!.Items.Count;
    }

    protected Task<int> OrderCountAsync() => Db.Orders.AsNoTracking().CountAsync();
}
