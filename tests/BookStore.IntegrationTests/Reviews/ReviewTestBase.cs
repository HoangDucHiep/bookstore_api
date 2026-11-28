using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Catalog.Books;
using BookStore.Application.Reviews;
using BookStore.IntegrationTests.Infrastructure;
using BookStore.IntegrationTests.Orders;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Reviews;

/// <summary>Helper cho test review: mua và hoàn thành đơn, gọi endpoint review, đọc điểm sách thật từ DB, và tính lại aggregate độc lập.</summary>
public abstract class ReviewTestBase(PostgresFixture postgres) : OrderTransitionTestBase(postgres)
{
    protected static string ReviewsUrl(Guid bookId) => $"/api/v1/books/{bookId}/reviews";

    protected static string MineUrl(Guid bookId) => $"{ReviewsUrl(bookId)}/mine";

    protected Task<HttpResponseMessage> PostReviewAsync(string? token, Guid bookId, int rating = 5, string? comment = "Hay") =>
        SendAsync(HttpMethod.Post, ReviewsUrl(bookId), token, new ReviewRequest(rating, comment));

    protected Task<HttpResponseMessage> PutReviewAsync(string? token, Guid bookId, int rating = 3, string? comment = "Sửa") =>
        SendAsync(HttpMethod.Put, MineUrl(bookId), token, new ReviewRequest(rating, comment));

    protected Task<HttpResponseMessage> DeleteReviewAsync(string? token, Guid bookId) =>
        SendAsync(HttpMethod.Delete, MineUrl(bookId), token);

    protected Task<HttpResponseMessage> GetMineAsync(string? token, Guid bookId) =>
        SendAsync(HttpMethod.Get, MineUrl(bookId), token);

    protected Task<HttpResponseMessage> ListReviewsAsync(Guid bookId, string query = "") =>
        SendAsync(HttpMethod.Get, ReviewsUrl(bookId) + query);

    protected static async Task<BookReviewsResponse> ReadListAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<BookReviewsResponse>())!;
    }

    protected static async Task<ReviewResponse> ReadReviewAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.Created)
    {
        response.StatusCode.Should().Be(expected, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
    }

    /// <summary>Đặt hàng COD rồi admin giao và hoàn thành đơn: khách trở thành Verified Purchase của sách.</summary>
    protected async Task<Guid> BuyAndCompleteAsync(string adminToken, Customer customer, Guid bookId, int quantity = 1)
    {
        var order = await PlaceCodOrderAsync(customer, bookId, quantity);
        await ReadOkOrderAsync(await ShipAsync(adminToken, order.Id));
        await ReadOkOrderAsync(await CompleteAsync(adminToken, order.Id));
        return order.Id;
    }

    protected async Task<(string Admin, BookDetailResponse Book, Customer Buyer)> ArrangeVerifiedBuyerAsync(
        string email = "buyer@example.com", int stock = 50)
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: stock);
        var buyer = await NewCustomerAsync(email);
        await BuyAndCompleteAsync(admin, buyer, book.Id);
        return (admin, book, buyer);
    }

    protected async Task<List<Customer>> NewVerifiedBuyersAsync(string admin, Guid bookId, int count, string prefix = "rv")
    {
        var buyers = await NewCustomersAsync(count, prefix);
        foreach (var buyer in buyers)
            await BuyAndCompleteAsync(admin, buyer, bookId);
        return buyers;
    }

    protected async Task<(decimal Average, int Count)> BookRatingInDbAsync(Guid bookId)
    {
        var book = await Db.Books.IgnoreQueryFilters().AsNoTracking().SingleAsync(b => b.Id == bookId);
        return (book.AverageRating, book.ReviewCount);
    }

    /// <summary>Aggregate tính lại độc lập từ bảng Reviews (SQL thô, không dùng code production) để so với giá trị đã lưu trên Book.</summary>
    protected async Task<(decimal Average, int Count)> FreshAggregateAsync(Guid bookId)
    {
        var rows = await Db.Reviews.AsNoTracking().Where(r => r.BookId == bookId && !r.IsHidden)
            .Select(r => r.Rating).ToListAsync();
        return rows.Count == 0
            ? (0m, 0)
            : (Math.Round((decimal)rows.Sum() / rows.Count, 2, MidpointRounding.AwayFromZero), rows.Count);
    }

    protected Task<int> ReviewRowsAsync(Guid bookId) => Db.Reviews.AsNoTracking().CountAsync(r => r.BookId == bookId);

    protected Task HideInDbAsync(Guid reviewId, bool hidden = true) =>
        Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Reviews" SET "IsHidden" = {hidden} WHERE "Id" = {reviewId}""");

    /// <summary>Phiên bản dòng (xmin) của Book; đổi mỗi lần dòng bị ghi nên dùng để chứng minh một thao tác có ghi hay không.</summary>
    protected async Task<long> BookXminAsync(Guid bookId) =>
        await Db.Database.SqlQuery<long>($"""SELECT xmin::text::bigint AS "Value" FROM "Books" WHERE "Id" = {bookId}""").SingleAsync();
}
