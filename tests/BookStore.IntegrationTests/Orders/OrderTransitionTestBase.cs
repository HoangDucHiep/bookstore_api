using System.Net.Http.Json;
using BookStore.Application.Catalog;
using BookStore.Application.Orders;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStore.IntegrationTests.Orders;

/// <summary>Helper cho test hủy đơn và chuyển trạng thái: tạo đơn COD, gọi endpoint, đọc trạng thái thật từ DB, đếm lần invalidate cache.</summary>
public abstract class OrderTransitionTestBase(PostgresFixture postgres) : CheckoutTestBase(postgres)
{
    protected sealed class SpyCatalogCache : ICatalogCache
    {
        public int BooksInvalidations;

        public Task<T> GetOrCreateAsync<T>(
            CatalogCacheRegion region, string key, Func<CancellationToken, Task<T>> factory, CancellationToken cancellationToken) =>
            factory(cancellationToken);

        public void Invalidate(CatalogCacheRegion region)
        {
            if (region == CatalogCacheRegion.Books)
                Interlocked.Increment(ref BooksInvalidations);
        }
    }

    protected readonly SpyCatalogCache Spy = new();

    protected override void ConfigureExtraServices(IServiceCollection services)
    {
        base.ConfigureExtraServices(services);
        foreach (var d in services.Where(d => d.ServiceType == typeof(ICatalogCache)).ToList())
            services.Remove(d);
        services.AddSingleton<ICatalogCache>(Spy);
    }

    protected async Task<OrderResponse> PlaceCodOrderAsync(Customer customer, Guid bookId, int quantity, string? couponCode = null)
    {
        await AddToCartAsync(customer, bookId, quantity);
        return await ReadOrderAsync(await CheckoutAsync(customer, couponCode));
    }

    protected Task<HttpResponseMessage> CancelAsync(string token, Guid orderId, string? reason = null) =>
        SendAsync(HttpMethod.Post, $"{OrdersUrl}/{orderId}/cancel", token, reason is null ? null : new { reason });

    protected Task<HttpResponseMessage> AdminCancelAsync(string adminToken, Guid orderId, string? reason = null) =>
        UpdateStatusAsync(adminToken, orderId, "Cancelled", reason);

    protected Task<HttpResponseMessage> ShipAsync(string adminToken, Guid orderId) =>
        UpdateStatusAsync(adminToken, orderId, "Shipping");

    protected Task<HttpResponseMessage> CompleteAsync(string adminToken, Guid orderId) =>
        UpdateStatusAsync(adminToken, orderId, "Completed");

    protected Task<HttpResponseMessage> UpdateStatusAsync(string adminToken, Guid orderId, string status, string? reason = null) =>
        SendAsync(HttpMethod.Put, $"/api/v1/admin/orders/{orderId}/status", adminToken, new { status, reason });

    protected static async Task<OrderResponse> ReadOkOrderAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<OrderResponse>())!;
    }

    protected Task<int> SoldCountOfAsync(Guid bookId) =>
        Db.Books.IgnoreQueryFilters().AsNoTracking().Where(b => b.Id == bookId).Select(b => b.SoldCount).SingleAsync();

    protected Task<Domain.Orders.Order> OrderInDbAsync(Guid orderId) =>
        Db.Orders.AsNoTracking().SingleAsync(o => o.Id == orderId);

    protected async Task<int> UsedCountOfAsync(Guid couponId) =>
        await Db.Coupons.IgnoreQueryFilters().AsNoTracking().Where(c => c.Id == couponId).Select(c => c.UsedCount).SingleAsync();

    protected Task<int> CouponUsageCountAsync(Guid orderId) =>
        Db.CouponUsages.AsNoTracking().CountAsync(u => u.OrderId == orderId);

    /// <summary>Dựng trạng thái mà IPN/job chưa có endpoint (VNPay Pending, VNPay Paid Processing...) bằng cách ghi thẳng vào DB.</summary>
    protected Task ForceOrderStateAsync(Guid orderId, string status, string paymentMethod, string paymentStatus) =>
        Db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "Orders" SET "Status" = {status}, "PaymentMethod" = {paymentMethod}, "PaymentStatus" = {paymentStatus} WHERE "Id" = {orderId}
            """);
}
