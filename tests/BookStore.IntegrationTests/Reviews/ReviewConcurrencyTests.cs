using System.Net;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Reviews;

/// <summary>Chạy trên PostgreSQL thật: chỉ DB mới chứng minh khóa dòng Book làm các lần ghi review cùng sách chạy tuần tự.</summary>
[Collection(PostgresCollection.Name)]
public class ReviewConcurrencyTests(PostgresFixture postgres) : ReviewTestBase(postgres)
{
    [Fact]
    public async Task Create_ManyUsersInParallelOnSameBook_LeaveAggregateEqualToFreshAggregate()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 100);
        var buyers = await NewVerifiedBuyersAsync(admin, book.Id, 12);

        var responses = await Task.WhenAll(buyers.Select((b, i) => PostReviewAsync(b.Token, book.Id, 1 + i % 5)));

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Created);
        (await ReviewRowsAsync(book.Id)).Should().Be(12);
        var stored = await BookRatingInDbAsync(book.Id);
        stored.Should().Be(await FreshAggregateAsync(book.Id));
        stored.Count.Should().Be(12);
    }

    [Fact]
    public async Task MixedWritesInParallel_AddEditDelete_LeaveAggregateEqualToFreshAggregate()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 100);
        var buyers = await NewVerifiedBuyersAsync(admin, book.Id, 12);
        foreach (var (buyer, i) in buyers.Take(8).Select((b, i) => (b, i)))
            await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 1 + i % 5));

        // 0-2 sửa, 3-5 xóa, 8-11 tạo mới; tất cả cùng lúc trên một sách.
        // Tra id trước: DbContext của test không dùng song song được.
        var ids = new Dictionary<string, Guid>();
        foreach (var buyer in buyers.Take(6))
            ids[buyer.Token] = await ReviewIdOfAsync(buyer.Token, book.Id);
        var tasks = new List<Task<HttpResponseMessage>>();
        tasks.AddRange(buyers.Take(3).Select(b =>
            SendAsync(HttpMethod.Put, ReviewUrl(ids[b.Token]), b.Token, new BookStore.Application.Reviews.ReviewRequest(5, null, "đổi"))));
        tasks.AddRange(buyers.Skip(3).Take(3).Select(b => SendAsync(HttpMethod.Delete, ReviewUrl(ids[b.Token]), b.Token)));
        tasks.AddRange(buyers.Skip(8).Select(b => PostReviewAsync(b.Token, book.Id, 2)));
        var responses = await Task.WhenAll(tasks);

        responses.Should().OnlyContain(r => (int)r.StatusCode < 300);
        (await BookRatingInDbAsync(book.Id)).Should().Be(await FreshAggregateAsync(book.Id));
        (await ReviewRowsAsync(book.Id)).Should().Be(8 - 3 + 4);
    }

    [Fact]
    public async Task ReviewsInParallelWithCheckoutAndAdminPut_NeverDeadlockOrFail500_AndKeepEveryColumnConsistent()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 200);
        var reviewers = await NewVerifiedBuyersAsync(admin, book.Id, 8);
        var shoppers = await NewCustomersAsync(6, "shop");
        foreach (var shopper in shoppers)
            await AddToCartAsync(shopper, book.Id, 2);
        var request = ReviewTests.UpdateRequestFor(book, book.Title, 0);

        var reviewTasks = reviewers.Select((r, i) => PostReviewAsync(r.Token, book.Id, 1 + i % 5));
        var checkoutTasks = shoppers.Select(s => CheckoutAsync(s));
        // PUT admin có thể bị 409 nếu dòng Book đã đổi (xmin); không bao giờ được 500.
        var currentStock = await StockOfAsync(book.Id);
        var putTasks = Enumerable.Range(0, 6).Select(_ =>
            SendAsync(HttpMethod.Put, $"/api/v1/admin/books/{book.Id}", admin, request with { Stock = currentStock }));

        var all = await Task.WhenAll(reviewTasks.Concat(checkoutTasks).Concat(putTasks).ToList());

        all.Should().NotContain(r => (int)r.StatusCode >= 500);
        all.Take(8).Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Created);
        all.Skip(8).Take(6).Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Created);
        (await BookRatingInDbAsync(book.Id)).Should().Be(await FreshAggregateAsync(book.Id));
        // Stock không được assert: PUT trong test này tự đọc Stock rồi ghi lại nên chính nó mới là thao tác đọc-rồi-ghi.
        var sold = await Db.OrderItems.AsNoTracking().Where(i => i.BookId == book.Id).SumAsync(i => i.Quantity);
        sold.Should().Be(2 * shoppers.Count + reviewers.Count);
    }

    [Fact]
    public async Task ReviewWrites_OnDifferentBooksInParallel_DoNotBlockEachOther()
    {
        var admin = await LoginAsAdminAsync();
        var bookA = await CreateBookAsync(admin, "Sách A");
        var bookB = await CreateBookAsync(admin, "Sách B");
        var buyer = await NewCustomerAsync("both@example.com");
        await BuyAndCompleteAsync(admin, buyer, bookA.Id);
        await BuyAndCompleteAsync(admin, buyer, bookB.Id);

        var responses = await Task.WhenAll(PostReviewAsync(buyer.Token, bookA.Id, 5), PostReviewAsync(buyer.Token, bookB.Id, 2));

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Created);
        (await BookRatingInDbAsync(bookA.Id)).Should().Be((5m, 1));
        (await BookRatingInDbAsync(bookB.Id)).Should().Be((2m, 1));
    }

    [Fact]
    public async Task List_WhileReviewsAreWrittenInParallel_EveryResponseIsInternallyConsistent()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 100);
        var buyers = await NewVerifiedBuyersAsync(admin, book.Id, 8);

        var writing = true;
        var writers = buyers.Select((b, i) => Task.Run(async () =>
        {
            for (var round = 0; round < 6; round++)
            {
                var created = await ReadReviewAsync(await PostReviewAsync(b.Token, book.Id, 1 + (i + round) % 5));
                await SendAsync(HttpMethod.Delete, ReviewUrl(created.Id), b.Token);
            }
        })).ToList();
        var readers = Enumerable.Range(0, 3).Select(_ => Task.Run(async () =>
        {
            var snapshots = new List<BookStore.Application.Reviews.BookReviewsResponse>();
            while (writing)
                snapshots.Add(await ReadListAsync(await ListReviewsAsync(book.Id, "?pageSize=100")));
            return snapshots;
        })).ToList();

        await Task.WhenAll(writers);
        writing = false;
        var all = (await Task.WhenAll(readers)).SelectMany(x => x).ToList();

        all.Should().NotBeEmpty();
        foreach (var snapshot in all)
        {
            // Cả ba lần đọc (tổng số, summary, trang) phải cùng một ảnh chụp dữ liệu.
            snapshot.Summary.ReviewCount.Should().Be(snapshot.Reviews.TotalCount);
            snapshot.Reviews.Items.Count.Should().Be(snapshot.Reviews.TotalCount);
            snapshot.Summary.Distribution.Values.Sum().Should().Be(snapshot.Summary.ReviewCount);
            snapshot.Reviews.Items.GroupBy(r => r.Rating).ToDictionary(g => g.Key, g => g.Count())
                .Should().BeEquivalentTo(snapshot.Summary.Distribution.Where(d => d.Value > 0).ToDictionary(d => d.Key, d => d.Value));
        }
    }
}
