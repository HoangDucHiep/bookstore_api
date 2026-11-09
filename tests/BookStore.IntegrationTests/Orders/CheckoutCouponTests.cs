using System.Net;
using BookStore.Domain.Coupons;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Orders;

[Collection(PostgresCollection.Name)]
public class CheckoutCouponTests(PostgresFixture postgres) : CheckoutTestBase(postgres)
{
    private async Task<string> CouponReasonAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        return (await ReadProblemAsync(response)).GetProperty("couponReason").GetString()!;
    }

    [Fact]
    public async Task Checkout_CouponAtUsageLimit_IsRejectedAndRollsBackStockOrdersAndUsage()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var coupon = await CreateCouponAsync(admin, "ONCE", usageLimit: 1);
        var winner = await NewCustomerAsync("winner@example.com");
        var loser = await NewCustomerAsync("loser@example.com");
        await AddToCartAsync(winner, book.Id, 1);
        await AddToCartAsync(loser, book.Id, 2);
        await ReadOrderAsync(await CheckoutAsync(winner, "ONCE"));

        var response = await CheckoutAsync(loser, "ONCE");

        (await CouponReasonAsync(response)).Should().Be("UsageLimitReached");
        // Kho đã bị trừ rồi mới tới bước coupon: giá trị 4 chứng minh phần của người thua đã được rollback.
        (await StockOfAsync(book.Id)).Should().Be(4);
        (await CartItemCountAsync(loser)).Should().Be(1);
        (await OrderCountAsync()).Should().Be(1);
        (await Db.CouponUsages.AsNoTracking().CountAsync()).Should().Be(1);
        (await Db.Coupons.AsNoTracking().SingleAsync(c => c.Id == coupon.Id)).UsedCount.Should().Be(1);
    }

    [Fact]
    public async Task Checkout_FiveUsersRaceForCouponWithOneUse_ExactlyOneGetsIt()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 50);
        var coupon = await CreateCouponAsync(admin, "ONCE", usageLimit: 1);
        var buyers = await NewCustomersAsync(5);
        foreach (var buyer in buyers)
            await AddToCartAsync(buyer, book.Id, 1);

        var responses = await Task.WhenAll(buyers.Select(b => CheckoutAsync(b, "ONCE")));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity).Should().Be(4);
        (await Db.Coupons.AsNoTracking().SingleAsync(c => c.Id == coupon.Id)).UsedCount.Should().Be(1);
        (await Db.CouponUsages.AsNoTracking().CountAsync()).Should().Be(1);
        (await OrderCountAsync()).Should().Be(1);
        // Chỉ người thắng bị trừ kho; bốn người thua đã rollback.
        (await StockOfAsync(book.Id)).Should().Be(49);
        (await Db.Orders.AsNoTracking().CountAsync(o => o.CouponId == coupon.Id)).Should().Be(1);
    }

    [Fact]
    public async Task Checkout_CouponWithPerUserLimitOne_SecondCheckoutByTheSameUserIsRejected()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        await CreateCouponAsync(admin, "ONEPER", perUserLimit: 1);
        var customer = await NewCustomerAsync("a@example.com");
        var other = await NewCustomerAsync("b@example.com");
        await AddToCartAsync(customer, book.Id, 1);
        await ReadOrderAsync(await CheckoutAsync(customer, "ONEPER"));
        await AddToCartAsync(customer, book.Id, 1);
        await AddToCartAsync(other, book.Id, 1);

        (await CouponReasonAsync(await CheckoutAsync(customer, "ONEPER"))).Should().Be("PerUserLimitReached");
        (await StockOfAsync(book.Id)).Should().Be(9);
        (await CartItemCountAsync(customer)).Should().Be(1);

        // Giới hạn theo user không ảnh hưởng người khác.
        (await ReadOrderAsync(await CheckoutAsync(other, "ONEPER"))).CouponCode.Should().Be("ONEPER");
    }

    [Theory]
    [InlineData("MISSING", "NotFound")]
    [InlineData("INACTIVE", "Inactive")]
    [InlineData("EXPIRED", "Expired")]
    [InlineData("BIGMIN", "BelowMinOrderAmount")]
    public async Task Checkout_InvalidCoupon_IsRejectedWithReasonAndNothingChanges(string code, string expectedReason)
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, price: 100_000, stock: 5);
        await CreateCouponAsync(admin, "INACTIVE", isActive: false);
        await CreateCouponAsync(admin, "BIGMIN", minOrder: 500_000);
        var expired = await CreateCouponAsync(admin, "EXPIRED", expiresIn: TimeSpan.FromDays(30));
        await Db.Coupons.Where(c => c.Id == expired.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.ExpiresAt, DateTime.UtcNow.AddMinutes(-1))
                .SetProperty(c => c.StartsAt, DateTime.UtcNow.AddDays(-2)));
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);

        var response = await CheckoutAsync(customer, code);

        (await CouponReasonAsync(response)).Should().Be(expectedReason);
        (await StockOfAsync(book.Id)).Should().Be(5);
        (await CartItemCountAsync(customer)).Should().Be(1);
        (await OrderCountAsync()).Should().Be(0);
        (await Db.CouponUsages.AsNoTracking().CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Checkout_WithoutCoupon_DoesNotTouchCouponCounters()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var coupon = await CreateCouponAsync(admin, "SALE10");
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);

        await ReadOrderAsync(await CheckoutAsync(customer));

        (await Db.Coupons.AsNoTracking().SingleAsync(c => c.Id == coupon.Id)).UsedCount.Should().Be(0);
        (await Db.CouponUsages.AsNoTracking().CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task CouponUsage_SecondUsageForTheSameOrder_ViolatesUniqueIndex()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var coupon = await CreateCouponAsync(admin, "SALE10");
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);
        var order = await ReadOrderAsync(await CheckoutAsync(customer, "SALE10"));
        var userId = await Db.Users.AsNoTracking().Where(u => u.Email == customer.Email).Select(u => u.Id).SingleAsync();

        Db.CouponUsages.Add(CouponUsage.Create(coupon.Id, userId, order.Id, 1, DateTime.UtcNow));
        var act = () => Db.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Checkout_CouponDeactivatedWhileCheckoutWaitsForItsRow_IsRejectedAndStockRestored()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var coupon = await CreateCouponAsync(admin, "SALE10");
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 2);

        // Giả lập admin đang tắt coupon: giữ khóa dòng coupon bằng một transaction chưa commit.
        await using var adminTx = await Db.Database.BeginTransactionAsync();
        await Db.Coupons.Where(c => c.Id == coupon.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.IsActive, false));

        var checkout = CheckoutAsync(customer, "SALE10");
        // Chờ tới khi checkout thực sự bị chặn ở khóa dòng (đã trừ kho rồi mới tới coupon).
        for (var i = 0; i < 200; i++)
        {
            var waiting = await Db.Database.SqlQuery<int>(
                $"SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE wait_event_type = 'Lock' AND datname = current_database()")
                .ToListAsync();
            if (waiting.Single() > 0)
                break;
            await Task.Delay(50);
        }

        checkout.IsCompleted.Should().BeFalse("checkout phải đợi khóa dòng coupon thay vì đọc bản cũ");
        await adminTx.CommitAsync();
        var response = await checkout;

        (await CouponReasonAsync(response)).Should().Be("Inactive");
        (await StockOfAsync(book.Id)).Should().Be(5);
        (await CartItemCountAsync(customer)).Should().Be(1);
        (await OrderCountAsync()).Should().Be(0);
        (await Db.Coupons.AsNoTracking().SingleAsync(c => c.Id == coupon.Id)).UsedCount.Should().Be(0);
    }
}
