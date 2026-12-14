using System.Net;
using BookStore.Application.Catalog;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace BookStore.IntegrationTests.Orders;

[Collection(PostgresCollection.Name)]
public class CheckoutCacheTests(PostgresFixture postgres) : CheckoutTestBase(postgres)
{
    private sealed class SpyCatalogCache : ICatalogCache
    {
        public int BooksInvalidations;
        public bool Throw;

        public Task<T> GetOrCreateAsync<T>(
            CatalogCacheRegion region, string key, Func<CancellationToken, Task<T>> factory, CancellationToken cancellationToken) =>
            factory(cancellationToken);

        public void Invalidate(CatalogCacheRegion region)
        {
            if (region == CatalogCacheRegion.Books)
                Interlocked.Increment(ref BooksInvalidations);
            if (Throw)
                throw new InvalidOperationException("Cache lỗi giả lập.");
        }
    }

    private readonly SpyCatalogCache _spy = new();

    protected override void ConfigureExtraServices(IServiceCollection services)
    {
        base.ConfigureExtraServices(services);
        foreach (var d in services.Where(d => d.ServiceType == typeof(ICatalogCache)).ToList())
            services.Remove(d);
        services.AddSingleton<ICatalogCache>(_spy);
    }

    [Fact]
    public async Task Checkout_Success_InvalidatesBookCacheOncePerOrder_AndRejectedCheckoutDoesNot()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 1);
        var buyers = await NewCustomersAsync(2);
        foreach (var buyer in buyers)
            await AddToCartAsync(buyer, book.Id, 1);
        var before = _spy.BooksInvalidations; // tạo sách ở trên đã tự invalidate

        var first = await CheckoutAsync(buyers[0]);
        first.StatusCode.Should().Be(HttpStatusCode.Created);
        _spy.BooksInvalidations.Should().Be(before + 1);

        (await CheckoutAsync(buyers[1])).StatusCode.Should().Be(HttpStatusCode.Conflict); // hết hàng
        (await CheckoutAsync(buyers[1], paymentMethod: "VNPay")).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable); // VNPay chưa cấu hình trong test này
        _spy.BooksInvalidations.Should().Be(before + 1);
    }

    [Fact]
    public async Task Checkout_WhenCacheInvalidationThrows_StillReturnsCreatedOrder()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 3);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);
        _spy.Throw = true;

        var order = await ReadOrderAsync(await CheckoutAsync(customer));

        order.Items.Should().ContainSingle();
        (await StockOfAsync(book.Id)).Should().Be(2);
        (await OrderCountAsync()).Should().Be(1);
    }
}
