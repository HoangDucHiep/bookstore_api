using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Stats;
using BookStore.Domain.Orders;
using BookStore.Infrastructure.Email;
using BookStore.Infrastructure.Persistence;
using BookStore.IntegrationTests.Infrastructure;
using BookStore.IntegrationTests.Orders;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BookStore.IntegrationTests.Stats;

[Collection(PostgresCollection.Name)]
public class AdminStatsTests(PostgresFixture postgres) : CheckoutTestBase(postgres)
{
    private const string StatsUrl = "/api/v1/admin/stats";

    private static readonly string[] AllUrls =
    [
        StatsUrl + "/overview",
        StatsUrl + "/revenue?from=2026-01-01&to=2026-01-31",
        StatsUrl + "/top-books",
    ];

    [Fact]
    public async Task Endpoints_WithoutToken_Return401()
    {
        foreach (var url in AllUrls)
            (await SendAsync(HttpMethod.Get, url)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Endpoints_AsCustomer_Return403()
    {
        var customer = await NewCustomerAsync("customer@example.com");
        foreach (var url in AllUrls)
            (await SendAsync(HttpMethod.Get, url, customer.Token)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Revenue_CountsOnlyPaidNonExpiredOrders()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, price: 100_000, stock: 50);
        var customer = await NewCustomerAsync("rev@example.com");
        var paidAt = new DateTime(2026, 3, 10, 5, 0, 0, DateTimeKind.Utc);

        var paid = await PlaceAsync(customer, book.Id);
        var completedCod = await PlaceAsync(customer, book.Id);
        var refunded = await PlaceAsync(customer, book.Id);
        var cancelledUnpaid = await PlaceAsync(customer, book.Id);
        await PlaceAsync(customer, book.Id); // Unpaid Processing: không tính
        var late = await PlaceAsync(customer, book.Id);

        await ForceAsync(paid, OrderStatus.Processing, PaymentStatus.Paid, paidAt);
        await ForceAsync(completedCod, OrderStatus.Completed, PaymentStatus.Paid, paidAt.AddHours(1));
        await ForceAsync(refunded, OrderStatus.Cancelled, PaymentStatus.Refunded, paidAt);
        await ForceAsync(cancelledUnpaid, OrderStatus.Cancelled, PaymentStatus.Unpaid, null);
        await ForceAsync(late, OrderStatus.Expired, PaymentStatus.Paid, paidAt);

        var expected = paid.Total + completedCod.Total;
        var revenue = await GetRevenueAsync(admin, "2026-03-01", "2026-03-31", "Day");
        revenue.TotalRevenue.Should().Be(expected);
        revenue.Points.Single(p => p.Period == new DateOnly(2026, 3, 10)).OrderCount.Should().Be(2);

        (await GetOverviewAsync(admin)).TotalRevenue.Should().Be(expected);
    }

    [Fact]
    public async Task Revenue_GroupsByVietnamTime_AroundMidnightBoundary()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, price: 100_000, stock: 50);
        var customer = await NewCustomerAsync("tz@example.com");

        var lastInJan = await PlaceAsync(customer, book.Id);
        var firstInFeb = await PlaceAsync(customer, book.Id);
        var evening = await PlaceAsync(customer, book.Id);
        var endOfFeb = await PlaceAsync(customer, book.Id);
        var firstInMar = await PlaceAsync(customer, book.Id);

        // 16:59:59Z = 23:59:59 VN; 17:00:00Z = 00:00:00 VN ngày hôm sau.
        await ForceAsync(lastInJan, OrderStatus.Completed, PaymentStatus.Paid, new DateTime(2026, 1, 31, 16, 59, 59, DateTimeKind.Utc));
        await ForceAsync(firstInFeb, OrderStatus.Completed, PaymentStatus.Paid, new DateTime(2026, 1, 31, 17, 0, 0, DateTimeKind.Utc));
        await ForceAsync(evening, OrderStatus.Completed, PaymentStatus.Paid, new DateTime(2026, 1, 31, 18, 0, 0, DateTimeKind.Utc));
        await ForceAsync(endOfFeb, OrderStatus.Completed, PaymentStatus.Paid, new DateTime(2026, 2, 28, 16, 59, 59, DateTimeKind.Utc));
        await ForceAsync(firstInMar, OrderStatus.Completed, PaymentStatus.Paid, new DateTime(2026, 2, 28, 17, 0, 0, DateTimeKind.Utc));

        var daily = await GetRevenueAsync(admin, "2026-01-31", "2026-03-01", "Day");
        daily.Points.Should().HaveCount(1 + 28 + 1);
        daily.Points.Single(p => p.Period == new DateOnly(2026, 1, 31)).OrderCount.Should().Be(1);
        daily.Points.Single(p => p.Period == new DateOnly(2026, 2, 1)).OrderCount.Should().Be(2);
        daily.Points.Single(p => p.Period == new DateOnly(2026, 2, 28)).OrderCount.Should().Be(1);
        daily.Points.Single(p => p.Period == new DateOnly(2026, 3, 1)).OrderCount.Should().Be(1);
        daily.Points.Single(p => p.Period == new DateOnly(2026, 2, 15)).Revenue.Should().Be(0);

        // Cận trên loại trừ 00:00 ngày 1/3 (VN); đơn cuối tháng 1 (VN) không nằm trong tháng 2.
        var feb = await GetRevenueAsync(admin, "2026-02-01", "2026-02-28", "Month");
        var point = feb.Points.Should().ContainSingle().Subject;
        point.Period.Should().Be(new DateOnly(2026, 2, 1));
        point.OrderCount.Should().Be(3);
        point.Revenue.Should().Be(firstInFeb.Total + evening.Total + endOfFeb.Total);

        var months = await GetRevenueAsync(admin, "2026-01-01", "2026-03-31", "Month");
        months.Points.Select(p => (p.Period.Month, p.OrderCount)).Should().Equal((1, 1), (2, 3), (3, 1));
    }

    [Theory]
    [InlineData("from=2026-02-02&to=2026-02-01")]
    [InlineData("from=2025-01-01&to=2026-01-02")]
    [InlineData("from=2026-02-01")]
    [InlineData("from=abc&to=2026-02-01")]
    [InlineData("from=2026-02-01&to=2026-02-02&groupBy=Year")]
    public async Task Revenue_InvalidRange_Returns400(string query)
    {
        var admin = await LoginAsAdminAsync();
        (await SendAsync(HttpMethod.Get, StatsUrl + "/revenue?" + query, admin)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Revenue_Range366Days_Returns200()
    {
        var admin = await LoginAsAdminAsync();
        var result = await GetRevenueAsync(admin, "2024-01-01", "2024-12-31", "Day");
        result.Points.Should().HaveCount(366).And.OnlyContain(p => p.Revenue == 0);
    }

    [Fact]
    public async Task Overview_ReturnsCountsPerStatusUsersAndLowStock()
    {
        var admin = await LoginAsAdminAsync();
        var low = await CreateBookAsync(admin, "Sắp hết", stock: 2);
        var edge = await CreateBookAsync(admin, "Đúng ngưỡng", stock: 5);
        await CreateBookAsync(admin, "Còn nhiều", stock: 6);
        var discontinued = await CreateBookAsync(admin, "Ngừng bán", stock: 1);
        var deleted = await CreateBookAsync(admin, "Đã xóa", stock: 0);
        await Db.Books.Where(b => b.Id == discontinued.Id).ExecuteUpdateAsync(s => s.SetProperty(b => b.IsDiscontinued, true));
        (await SendAsync(HttpMethod.Delete, "/api/v1/admin/books/" + deleted.Id, admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var customerA = await NewCustomerAsync("a@example.com");
        await NewCustomerAsync("b@example.com");
        var o1 = await PlaceAsync(customerA, low.Id);
        var o2 = await PlaceAsync(customerA, edge.Id);
        await PlaceAsync(customerA, edge.Id);
        await ForceAsync(o1, OrderStatus.Cancelled, PaymentStatus.Unpaid, null);
        await ForceAsync(o2, OrderStatus.Shipping, PaymentStatus.Unpaid, null);

        var overview = await GetOverviewAsync(admin);

        overview.TotalCustomers.Should().Be(2);
        overview.TotalRevenue.Should().Be(0);
        overview.OrdersByStatus.Should().HaveCount(Enum.GetValues<OrderStatus>().Length);
        overview.OrdersByStatus.Single(s => s.Status == OrderStatus.Cancelled).Count.Should().Be(1);
        overview.OrdersByStatus.Single(s => s.Status == OrderStatus.Shipping).Count.Should().Be(1);
        overview.OrdersByStatus.Single(s => s.Status == OrderStatus.Processing).Count.Should().Be(1);
        overview.OrdersByStatus.Single(s => s.Status == OrderStatus.Expired).Count.Should().Be(0);
        overview.LowStockThreshold.Should().Be(5);
        overview.LowStockBooks.Select(b => b.Title).Should().Equal("Sắp hết", "Đúng ngưỡng");
    }

    [Fact]
    public async Task Overview_CustomThresholdAndLimit_AreApplied()
    {
        var admin = await LoginAsAdminAsync();
        await CreateBookAsync(admin, "A", stock: 1);
        await CreateBookAsync(admin, "B", stock: 2);
        await CreateBookAsync(admin, "C", stock: 9);

        var response = await SendAsync(HttpMethod.Get, StatsUrl + "/overview?lowStockThreshold=10&lowStockLimit=2", admin);
        var overview = (await response.Content.ReadFromJsonAsync<AdminStatsOverviewResponse>())!;
        overview.LowStockBooks.Select(b => b.Title).Should().Equal("A", "B");

        (await SendAsync(HttpMethod.Get, StatsUrl + "/overview?lowStockThreshold=-1", admin)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync(HttpMethod.Get, StatsUrl + "/overview?lowStockLimit=0", admin)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task TopBooks_OrdersBySoldCountExcludesDeletedAndRespectsLimit()
    {
        var admin = await LoginAsAdminAsync();
        var a = await CreateBookAsync(admin, "A", stock: 10);
        var b = await CreateBookAsync(admin, "B", stock: 10);
        var c = await CreateBookAsync(admin, "C", stock: 10);
        await CreateBookAsync(admin, "None", stock: 10);
        var deleted = await CreateBookAsync(admin, "Deleted", stock: 10);
        await SetSoldAsync(a.Id, 5);
        await SetSoldAsync(b.Id, 9);
        await SetSoldAsync(c.Id, 1);
        await SetSoldAsync(deleted.Id, 100);
        (await SendAsync(HttpMethod.Delete, "/api/v1/admin/books/" + deleted.Id, admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var all = await GetTopBooksAsync(admin, "");
        all.Select(x => (x.Title, x.SoldCount)).Should().Equal(("B", 9), ("A", 5), ("C", 1));

        (await GetTopBooksAsync(admin, "?limit=2")).Select(x => x.Title).Should().Equal("B", "A");
        (await SendAsync(HttpMethod.Get, StatsUrl + "/top-books?limit=0", admin)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync(HttpMethod.Get, StatsUrl + "/top-books?limit=51", admin)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Stats_ExecuteConstantQueryCountRegardlessOfData()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 100);
        var customer = await NewCustomerAsync("n1@example.com");
        var counter = new SqlCommandCounter();
        using var factory = new BookStoreApiFactory(Db.Database.GetConnectionString()!)
            .WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                foreach (var d in services.Where(d => d.ServiceType == typeof(IHostedService)
                                                      && d.ImplementationType == typeof(EmailOutboxWorker)).ToList())
                    services.Remove(d);
                services.Remove(services.Single(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>)));
                services.AddDbContext<AppDbContext>(o => o.UseNpgsql(Db.Database.GetConnectionString()!).AddInterceptors(counter));
            }));
        using var client = factory.CreateClient();

        var urls = new[]
        {
            StatsUrl + "/overview",
            StatsUrl + "/revenue?from=2026-03-01&to=2026-03-31",
            StatsUrl + "/revenue?from=2026-01-01&to=2026-03-31&groupBy=Month",
            StatsUrl + "/top-books",
        };

        async Task<int[]> MeasureAsync()
        {
            var counts = new List<int>();
            foreach (var url in urls)
            {
                counter.Reset();
                var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Authorization = new("Bearer", admin);
                (await client.SendAsync(request)).StatusCode.Should().Be(HttpStatusCode.OK);
                counts.Add(counter.Count);
            }
            return [.. counts];
        }

        var small = await MeasureAsync();
        for (var i = 0; i < 4; i++)
        {
            var order = await PlaceAsync(customer, book.Id);
            await ForceAsync(order, OrderStatus.Completed, PaymentStatus.Paid, new DateTime(2026, 3, 5 + i, 3, 0, 0, DateTimeKind.Utc));
            await CreateBookAsync(admin, "Extra " + i, stock: 1);
        }
        var large = await MeasureAsync();

        large.Should().Equal(small);
        small.Should().Equal(4, 1, 1, 1);
    }

    private sealed record PlacedOrder(Guid Id, decimal Total);

    private async Task<PlacedOrder> PlaceAsync(Customer customer, Guid bookId)
    {
        await AddToCartAsync(customer, bookId, 1);
        var order = await ReadOrderAsync(await CheckoutAsync(customer));
        return new PlacedOrder(order.Id, order.Total);
    }

    private Task ForceAsync(PlacedOrder order, OrderStatus status, PaymentStatus payment, DateTime? paidAt) =>
        Db.Orders.Where(o => o.Id == order.Id).ExecuteUpdateAsync(s => s
            .SetProperty(o => o.Status, status)
            .SetProperty(o => o.PaymentStatus, payment)
            .SetProperty(o => o.PaidAt, paidAt));

    private Task SetSoldAsync(Guid bookId, int sold) =>
        Db.Books.Where(b => b.Id == bookId).ExecuteUpdateAsync(s => s.SetProperty(b => b.SoldCount, sold));

    private async Task<RevenueStatsResponse> GetRevenueAsync(string admin, string from, string to, string groupBy)
    {
        var response = await SendAsync(HttpMethod.Get, $"{StatsUrl}/revenue?from={from}&to={to}&groupBy={groupBy}", admin);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<RevenueStatsResponse>())!;
    }

    private async Task<AdminStatsOverviewResponse> GetOverviewAsync(string admin)
    {
        var response = await SendAsync(HttpMethod.Get, StatsUrl + "/overview", admin);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AdminStatsOverviewResponse>())!;
    }

    private async Task<List<TopBookResponse>> GetTopBooksAsync(string admin, string query)
    {
        var response = await SendAsync(HttpMethod.Get, StatsUrl + "/top-books" + query, admin);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<List<TopBookResponse>>())!;
    }

    private sealed class SqlCommandCounter : DbCommandInterceptor
    {
        public int Count { get; private set; }

        public void Reset() => Count = 0;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Count++;
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
