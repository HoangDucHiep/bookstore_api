using System.Net;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Orders;

/// <summary>Các test song song chạy trên PostgreSQL thật: chỉ DB mới chứng minh được khóa và câu lệnh nguyên tử hoạt động.</summary>
[Collection(PostgresCollection.Name)]
public class CheckoutConcurrencyTests(PostgresFixture postgres) : CheckoutTestBase(postgres)
{
    [Fact]
    public async Task Checkout_TwoUsersBuyLastCopyInParallel_ExactlyOneSucceedsAndStockIsZero()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 1);
        var buyers = await NewCustomersAsync(2);
        foreach (var buyer in buyers)
            await AddToCartAsync(buyer, book.Id, 1);

        var responses = await Task.WhenAll(buyers.Select(b => CheckoutAsync(b)));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(1);
        (await StockOfAsync(book.Id)).Should().Be(0);
        (await OrderCountAsync()).Should().Be(1);

        // Người thua giữ nguyên giỏ và nhận danh sách item lỗi.
        var loserIndex = Array.FindIndex(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        (await CartItemCountAsync(buyers[loserIndex])).Should().Be(1);
        (await ReadProblemAsync(responses[loserIndex])).GetProperty("invalidItems").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task Checkout_SameUserTwiceInParallel_CreatesExactlyOneOrderAndDeductsOnce()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 5);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 2);

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => CheckoutAsync(customer)));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity).Should().Be(3); // giỏ đã rỗng
        (await StockOfAsync(book.Id)).Should().Be(3);
        (await OrderCountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Checkout_SameUserOneBookStockOne_ParallelNeverGoesNegative()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 1);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);

        var responses = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => CheckoutAsync(customer)));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        (await StockOfAsync(book.Id)).Should().Be(0);
        (await OrderCountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Checkout_TenBuyersForThreeCopies_ExactlyThreeSucceed()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 3);
        var buyers = await NewCustomersAsync(10);
        foreach (var buyer in buyers)
            await AddToCartAsync(buyer, book.Id, 1);

        var responses = await Task.WhenAll(buyers.Select(b => CheckoutAsync(b)));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(3);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(7);
        (await StockOfAsync(book.Id)).Should().Be(0);
        (await OrderCountAsync()).Should().Be(3);
        (await Db.OrderItems.AsNoTracking().SumAsync(i => i.Quantity)).Should().Be(3);
    }

    [Fact]
    public async Task Checkout_OverlappingMultiBookCartsInOppositeOrder_DoNotDeadlockAndKeepStockConsistent()
    {
        var admin = await LoginAsAdminAsync();
        var first = await CreateBookAsync(admin, "Sách một", stock: 6);
        var second = await CreateBookAsync(admin, "Sách hai", stock: 6);
        var buyers = await NewCustomersAsync(6);
        for (var i = 0; i < buyers.Count; i++)
        {
            // Thứ tự thêm vào giỏ ngược nhau; checkout vẫn phải khóa theo BookId tăng dần.
            var books = i % 2 == 0 ? new[] { first, second } : new[] { second, first };
            foreach (var book in books)
                await AddToCartAsync(buyers[i], book.Id, 1);
        }

        var responses = await Task.WhenAll(buyers.Select(b => CheckoutAsync(b)));

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Created);
        (await StockOfAsync(first.Id)).Should().Be(0);
        (await StockOfAsync(second.Id)).Should().Be(0);
    }

    [Fact]
    public async Task Checkout_TwentyParallelCheckouts_ProduceUniqueGaplessOrderNumbers()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 100);
        var buyers = await NewCustomersAsync(20);
        foreach (var buyer in buyers)
            await AddToCartAsync(buyer, book.Id, 1);

        var responses = await Task.WhenAll(buyers.Select(b => CheckoutAsync(b)));

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Created);
        var numbers = await Db.Orders.AsNoTracking().Select(o => o.OrderNumber).ToListAsync();
        numbers.Should().HaveCount(20).And.OnlyHaveUniqueItems();
        numbers.Select(n => int.Parse(n[^4..])).Order().Should().Equal(Enumerable.Range(1, 20));
        (await Db.OrderNumberCounters.AsNoTracking().SingleAsync()).LastValue.Should().Be(20); // không lỗ hổng, không số bị bỏ phí
        (await StockOfAsync(book.Id)).Should().Be(80);
    }
}
