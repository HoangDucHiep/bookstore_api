using System.Net;
using BookStore.Application.Common.Interfaces;
using BookStore.Infrastructure.Email;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStore.IntegrationTests.Orders;

/// <summary>Ép lỗi sau khi kho, coupon và bộ đếm mã đơn đã bị cập nhật để chứng minh rollback trả DB về nguyên trạng.</summary>
[Collection(PostgresCollection.Name)]
public class CheckoutFaultTests(PostgresFixture postgres) : CheckoutTestBase(postgres)
{
    // Chỉ làm hỏng email đơn hàng; email đăng ký (dùng để dựng tài khoản test) vẫn đi qua outbox thật.
    private sealed class ThrowingEmailOutbox(EmailOutboxService inner) : IEmailOutbox
    {
        public void Enqueue(string to, string subject, string templateName, IReadOnlyDictionary<string, string> data)
        {
            if (templateName == "order-placed")
                throw new InvalidOperationException("Lỗi giả lập khi ghi email.");
            inner.Enqueue(to, subject, templateName, data);
        }
    }

    protected override void ConfigureExtraServices(IServiceCollection services)
    {
        base.ConfigureExtraServices(services);
        foreach (var d in services.Where(d => d.ServiceType == typeof(IEmailOutbox)).ToList())
            services.Remove(d);
        services.AddScoped<IEmailOutbox>(sp => new ThrowingEmailOutbox(ActivatorUtilities.CreateInstance<EmailOutboxService>(sp)));
    }

    [Fact]
    public async Task Checkout_FailureAfterStockCouponAndCounterUpdates_LeavesDatabaseUnchanged()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var coupon = await CreateCouponAsync(admin, "SALE10", usageLimit: 3);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 2);

        var response = await CheckoutAsync(customer, "SALE10");

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        (await StockOfAsync(book.Id)).Should().Be(5);
        (await Db.Coupons.AsNoTracking().SingleAsync(c => c.Id == coupon.Id)).UsedCount.Should().Be(0);
        (await Db.CouponUsages.AsNoTracking().CountAsync()).Should().Be(0);
        (await OrderCountAsync()).Should().Be(0);
        (await Db.OrderItems.AsNoTracking().CountAsync()).Should().Be(0);
        (await Db.OrderNumberCounters.AsNoTracking().CountAsync()).Should().Be(0);
        (await CartItemCountAsync(customer)).Should().Be(1);
        (await Db.EmailOutbox.AsNoTracking().CountAsync(e => e.TemplateName == "order-placed")).Should().Be(0);
    }
}
