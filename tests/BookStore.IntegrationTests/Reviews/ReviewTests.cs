using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Catalog.Books;
using BookStore.Application.Reviews;
using BookStore.Domain.Reviews;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Reviews;

[Collection(PostgresCollection.Name)]
public class ReviewTests(PostgresFixture postgres) : ReviewTestBase(postgres)
{
    // ---- Verified Purchase ----

    [Fact]
    public async Task Create_NoOrderAtAll_IsForbidden_AndNothingIsWritten()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var customer = await NewCustomerAsync("a@example.com");

        var response = await PostReviewAsync(customer.Token, book.Id);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ReviewRowsAsync(book.Id)).Should().Be(0);
        (await BookRatingInDbAsync(book.Id)).Should().Be((0m, 0));
    }

    [Theory]
    [InlineData("Pending", "VNPay", "Unpaid")]
    [InlineData("Processing", "COD", "Unpaid")]
    [InlineData("Shipping", "COD", "Unpaid")]
    [InlineData("Cancelled", "COD", "Unpaid")]
    [InlineData("Expired", "VNPay", "Unpaid")]
    public async Task Create_OrderNotCompleted_IsForbidden(string status, string method, string payment)
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var customer = await NewCustomerAsync("a@example.com");
        var order = await PlaceCodOrderAsync(customer, book.Id, 1);
        await ForceOrderStateAsync(order.Id, status, method, payment);

        var response = await PostReviewAsync(customer.Token, book.Id);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ReviewRowsAsync(book.Id)).Should().Be(0);
    }

    [Fact]
    public async Task Create_CompletedOrderOfAnotherUser_IsForbidden()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var buyer = await NewCustomerAsync("buyer@example.com");
        var stranger = await NewCustomerAsync("stranger@example.com");
        await BuyAndCompleteAsync(admin, buyer, book.Id);

        (await PostReviewAsync(stranger.Token, book.Id)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Create_CompletedOrderContainingOtherBookOnly_IsForbidden()
    {
        var admin = await LoginAsAdminAsync();
        var bought = await CreateBookAsync(admin, "Sách đã mua");
        var other = await CreateBookAsync(admin, "Sách khác");
        var buyer = await NewCustomerAsync("buyer@example.com");
        await BuyAndCompleteAsync(admin, buyer, bought.Id);

        (await PostReviewAsync(buyer.Token, other.Id)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Create_CompletedOrder_Returns201WithLocationAndUpdatesBook()
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync();

        var response = await PostReviewAsync(buyer.Token, book.Id, 4, "  Rất hay  ");

        var review = await ReadReviewAsync(response);
        response.Headers.Location!.ToString().Should().Be(MineUrl(book.Id));
        review.Rating.Should().Be(4);
        review.Content.Should().Be("Rất hay");
        review.ReviewerName.Should().Be("Nguyễn An");
        (await BookRatingInDbAsync(book.Id)).Should().Be((4m, 1));
    }

    [Fact]
    public async Task Create_BookDiscontinuedAfterPurchase_StillAllowedAndListable()
    {
        var (admin, book, buyer) = await ArrangeVerifiedBuyerAsync();
        await Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Books" SET "IsDiscontinued" = true WHERE "Id" = {book.Id}""");

        (await PostReviewAsync(buyer.Token, book.Id, 5)).StatusCode.Should().Be(HttpStatusCode.Created);

        var list = await ReadListAsync(await ListReviewsAsync(book.Id));
        list.Reviews.TotalCount.Should().Be(1);
        _ = admin;
    }

    [Fact]
    public async Task AllEndpoints_BookSoftDeleted_AreNotFound_ButExistingRowsAreKept()
    {
        var (admin, book, buyer) = await ArrangeVerifiedBuyerAsync();
        (await PostReviewAsync(buyer.Token, book.Id)).StatusCode.Should().Be(HttpStatusCode.Created);
        (await SendAsync(HttpMethod.Delete, $"/api/v1/admin/books/{book.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await ListReviewsAsync(book.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await PutReviewAsync(buyer.Token, book.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await DeleteReviewAsync(buyer.Token, book.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ReviewRowsAsync(book.Id)).Should().Be(1);

        var buyer2 = await NewCustomerAsync("late@example.com");
        (await PostReviewAsync(buyer2.Token, book.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Create_UnknownBook_IsNotFound()
    {
        var customer = await NewCustomerAsync("a@example.com");

        (await PostReviewAsync(customer.Token, Guid.NewGuid())).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ListReviewsAsync(Guid.NewGuid())).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ---- One review per book per user ----

    [Fact]
    public async Task Create_Second_IsConflict_AndKeepsFirst()
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync();
        await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 5, "Lần 1"));

        (await PostReviewAsync(buyer.Token, book.Id, 1, "Lần 2")).StatusCode.Should().Be(HttpStatusCode.Conflict);

        var row = await Db.Reviews.AsNoTracking().SingleAsync(r => r.BookId == book.Id);
        row.Rating.Should().Be(5);
        row.Content.Should().Be("Lần 1");
        (await BookRatingInDbAsync(book.Id)).Should().Be((5m, 1));
    }

    [Fact]
    public async Task Create_ParallelDoubleSubmit_ExactlyOneRowAndOneCreated()
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => PostReviewAsync(buyer.Token, book.Id, 1 + i % 5)));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(5);
        (await ReviewRowsAsync(book.Id)).Should().Be(1);
        (await BookRatingInDbAsync(book.Id)).Should().Be(await FreshAggregateAsync(book.Id));
    }

    // ---- Read mine ----

    [Fact]
    public async Task GetMine_ReturnsOwnReview_AndLocationOfCreateResolvesToIt()
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync();
        var created = await PostReviewAsync(buyer.Token, book.Id, 4, "Hay");
        var review = await ReadReviewAsync(created);

        var response = await SendAsync(HttpMethod.Get, created.Headers.Location!.ToString(), buyer.Token);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var mine = (await response.Content.ReadFromJsonAsync<MyReviewResponse>())!;
        mine.Id.Should().Be(review.Id);
        mine.Rating.Should().Be(4);
        mine.Status.Should().Be(ReviewStatus.Visible);
    }

    [Fact]
    public async Task GetMine_HiddenReview_IsReturnedWithIsHiddenFlag()
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync();
        var review = await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 2));
        await HideInDbAsync(review.Id);

        var response = await GetMineAsync(buyer.Token, book.Id);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<MyReviewResponse>())!.Status.Should().Be(ReviewStatus.Hidden);
    }

    [Fact]
    public async Task GetMine_NoReviewOrOtherUsersReview_IsNotFound_AndUnauthenticatedIs401()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var buyers = await NewVerifiedBuyersAsync(admin, book.Id, 2);
        await ReadReviewAsync(await PostReviewAsync(buyers[0].Token, book.Id, 5));

        (await GetMineAsync(buyers[1].Token, book.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await GetMineAsync(null, book.Id)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetMine_BookSoftDeleted_IsNotFound()
    {
        var (admin, book, buyer) = await ArrangeVerifiedBuyerAsync();
        await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id));
        await SendAsync(HttpMethod.Delete, $"/api/v1/admin/books/{book.Id}", admin);

        (await GetMineAsync(buyer.Token, book.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ---- Edit / delete mine ----

    [Fact]
    public async Task Update_NoReview_IsNotFound_AndDelete_IsNotFound()
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync();

        (await PutReviewAsync(buyer.Token, book.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await DeleteReviewAsync(buyer.Token, book.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Update_AndDelete_OnlyAffectCallersOwnReview()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var buyers = await NewVerifiedBuyersAsync(admin, book.Id, 2);
        await ReadReviewAsync(await PostReviewAsync(buyers[0].Token, book.Id, 5, "của A"));
        // B chưa review: các endpoint "mine" của B không bao giờ chạm review của A.
        (await PutReviewAsync(buyers[1].Token, book.Id, 1)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await DeleteReviewAsync(buyers[1].Token, book.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var row = await Db.Reviews.AsNoTracking().SingleAsync(r => r.BookId == book.Id);
        row.Rating.Should().Be(5);
        row.Content.Should().Be("của A");
    }

    [Fact]
    public async Task UpdateAndDelete_OtherUsersReviewId_Returns404AndLeavesReviewUntouched()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var buyers = await NewVerifiedBuyersAsync(admin, book.Id, 2);
        var reviewOfA = await ReadReviewAsync(await PostReviewAsync(buyers[0].Token, book.Id, 5, "của A"));

        // B biết id review của A (id công khai trong danh sách review) nhưng vẫn không sửa/xóa được, và không biết nó có tồn tại.
        (await SendAsync(HttpMethod.Put, ReviewUrl(reviewOfA.Id), buyers[1].Token, new ReviewRequest(1, null, "phá")))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Delete, ReviewUrl(reviewOfA.Id), buyers[1].Token)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var row = await Db.Reviews.AsNoTracking().SingleAsync(r => r.Id == reviewOfA.Id);
        row.Rating.Should().Be(5);
        row.Content.Should().Be("của A");
        (await BookRatingInDbAsync(book.Id)).Should().Be((5m, 1));
    }

    [Fact]
    public async Task UpdateAndDelete_ById_WorkForOwner()
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync();
        var review = await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 5, "Hay", "Tiêu đề"));

        var updated = await ReadReviewAsync(
            await SendAsync(HttpMethod.Put, ReviewUrl(review.Id), buyer.Token, new ReviewRequest(2, "Tiêu đề mới", "Đổi ý")),
            HttpStatusCode.OK);
        updated.Title.Should().Be("Tiêu đề mới");
        updated.Content.Should().Be("Đổi ý");
        (await BookRatingInDbAsync(book.Id)).Should().Be((2m, 1));

        (await SendAsync(HttpMethod.Delete, ReviewUrl(review.Id), buyer.Token)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await BookRatingInDbAsync(book.Id)).Should().Be((0m, 0));
    }

    [Fact]
    public async Task OldMineWriteRoutes_AreGone()
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync();
        await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 5));

        (await SendAsync(HttpMethod.Put, MineUrl(book.Id), buyer.Token, new ReviewRequest(1, null, null)))
            .IsSuccessStatusCode.Should().BeFalse();
        (await SendAsync(HttpMethod.Delete, MineUrl(book.Id), buyer.Token)).IsSuccessStatusCode.Should().BeFalse();
        (await Db.Reviews.AsNoTracking().SingleAsync(r => r.BookId == book.Id)).Rating.Should().Be(5);
    }

    [Fact]
    public async Task Create_LinksLatestCompletedOrderContainingBook_AndStoresTitle()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 10);
        var buyer = await NewCustomerAsync("buyer@example.com");
        var firstOrder = await BuyAndCompleteAsync(admin, buyer, book.Id);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(5);
        var latestOrder = await BuyAndCompleteAsync(admin, buyer, book.Id);

        var review = await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 4, "Nội dung", "  Đáng mua  "));

        review.Title.Should().Be("Đáng mua");
        var row = await Db.Reviews.AsNoTracking().SingleAsync(r => r.Id == review.Id);
        row.OrderId.Should().Be(latestOrder).And.NotBe(firstOrder);

        var mine = (await (await GetMineAsync(buyer.Token, book.Id)).Content.ReadFromJsonAsync<MyReviewResponse>())!;
        mine.OrderId.Should().Be(latestOrder);
        mine.Status.Should().Be(ReviewStatus.Visible);
    }

    [Fact]
    public async Task Update_Hidden_IsRejected_AndRatingUnchanged()
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync();
        var review = await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 5));
        await HideInDbAsync(review.Id);

        var response = await PutReviewAsync(buyer.Token, book.Id, 1, "né kiểm duyệt");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var row = await Db.Reviews.AsNoTracking().SingleAsync(r => r.Id == review.Id);
        row.Rating.Should().Be(5);
        row.Status.Should().Be(ReviewStatus.Hidden);
    }

    [Fact]
    public async Task Delete_ThenReview_WorksAgain_ForVisibleReview()
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync();
        var first = await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 2));
        (await DeleteReviewAsync(buyer.Token, book.Id)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ReviewRowsAsync(book.Id)).Should().Be(0);
        (await BookRatingInDbAsync(book.Id)).Should().Be((0m, 0));

        var second = await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 4));

        second.Id.Should().NotBe(first.Id);
        (await BookRatingInDbAsync(book.Id)).Should().Be((4m, 1));
    }

    [Fact]
    public async Task Delete_HiddenReview_IsRejected_SoModerationCannotBeEvaded()
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync();
        var review = await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 1));
        await HideInDbAsync(review.Id);

        var response = await DeleteReviewAsync(buyer.Token, book.Id);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadAsStringAsync()).Should().Contain("ẩn");
        (await Db.Reviews.AsNoTracking().SingleAsync(r => r.Id == review.Id)).Status.Should().Be(ReviewStatus.Hidden);
        (await PostReviewAsync(buyer.Token, book.Id, 5)).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    // ---- Auth and validation ----

    [Fact]
    public async Task Writes_Unauthenticated_Return401_AndListIsPublic()
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync();
        await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id));

        (await PostReviewAsync(null, book.Id)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await PutReviewAsync(null, book.Id)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await DeleteReviewAsync(null, book.Id)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ListReviewsAsync(book.Id)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task Create_RatingOutOfRange_Returns400(int rating)
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync();

        (await PostReviewAsync(buyer.Token, book.Id, rating)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ReviewRowsAsync(book.Id)).Should().Be(0);
    }

    [Fact]
    public async Task CreateAndUpdate_CommentTooLong_Returns400_AndMaxLengthIsAccepted()
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync();

        (await PostReviewAsync(buyer.Token, book.Id, 4, new string('a', 2001))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await PostReviewAsync(buyer.Token, book.Id, 4, new string('a', 2000))).StatusCode.Should().Be(HttpStatusCode.Created);
        (await PutReviewAsync(buyer.Token, book.Id, 4, new string('b', 2001))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Create_BlankComment_IsAllowed_AndStoredAsNull()
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync();

        var review = await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 3, "   "));

        review.Content.Should().BeNull();
    }

    // ---- Aggregates ----

    [Fact]
    public async Task Aggregates_AfterAddEditDelete_AreRecalculatedFromScratch()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var buyers = await NewVerifiedBuyersAsync(admin, book.Id, 3);

        await ReadReviewAsync(await PostReviewAsync(buyers[0].Token, book.Id, 5));
        (await BookRatingInDbAsync(book.Id)).Should().Be((5m, 1));
        await ReadReviewAsync(await PostReviewAsync(buyers[1].Token, book.Id, 4));
        await ReadReviewAsync(await PostReviewAsync(buyers[2].Token, book.Id, 4));
        (await BookRatingInDbAsync(book.Id)).Should().Be((4.33m, 3));

        await ReadReviewAsync(await PutReviewAsync(buyers[0].Token, book.Id, 1), HttpStatusCode.OK);
        (await BookRatingInDbAsync(book.Id)).Should().Be((3m, 3)); // (1 + 4 + 4) / 3

        (await DeleteReviewAsync(buyers[1].Token, book.Id)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await BookRatingInDbAsync(book.Id)).Should().Be((2.5m, 2)); // (1 + 4) / 2

        (await DeleteReviewAsync(buyers[0].Token, book.Id)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await DeleteReviewAsync(buyers[2].Token, book.Id)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await BookRatingInDbAsync(book.Id)).Should().Be((0m, 0));
    }

    [Fact]
    public async Task Aggregates_AverageRoundsToTwoDecimals_AwayFromZero()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var buyers = await NewVerifiedBuyersAsync(admin, book.Id, 8);

        // 5 + 7 * 4 = 33; 33 / 8 = 4.125 phải lưu là 4.13.
        for (var i = 0; i < buyers.Count; i++)
            await ReadReviewAsync(await PostReviewAsync(buyers[i].Token, book.Id, i == 0 ? 5 : 4));

        (await BookRatingInDbAsync(book.Id)).Should().Be((4.13m, 8));
    }

    [Fact]
    public async Task Aggregates_ReviewHiddenDirectlyInDb_IsExcludedAfterRecalculation()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var buyers = await NewVerifiedBuyersAsync(admin, book.Id, 3);
        var reviews = new List<ReviewResponse>();
        foreach (var (buyer, rating) in buyers.Zip([5, 1, 3]))
            reviews.Add(await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, rating)));
        (await BookRatingInDbAsync(book.Id)).Should().Be((3m, 3));

        await HideInDbAsync(reviews[1].Id); // ẩn review 1 sao

        await using (var transaction = await Db.Database.BeginTransactionAsync())
        {
            var summary = await new BookRatingService(Db).RecalculateAsync(book.Id, CancellationToken.None);
            await transaction.CommitAsync();
            summary.ReviewCount.Should().Be(2);
            summary.AverageRating.Should().Be(4m);
        }

        (await BookRatingInDbAsync(book.Id)).Should().Be((4m, 2));

        await HideInDbAsync(reviews[1].Id, hidden: false);
        await using (var transaction = await Db.Database.BeginTransactionAsync())
        {
            await new BookRatingService(Db).RecalculateAsync(book.Id, CancellationToken.None);
            await transaction.CommitAsync();
        }
        (await BookRatingInDbAsync(book.Id)).Should().Be((3m, 3));
    }

    [Fact]
    public async Task Recalculate_OutsideTransaction_Throws()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);

        var act = () => new BookRatingService(Db).RecalculateAsync(book.Id, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Recalculate_BookSoftDeleted_StillWorks()
    {
        var (admin, book, buyer) = await ArrangeVerifiedBuyerAsync();
        var review = await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 5));
        await SendAsync(HttpMethod.Delete, $"/api/v1/admin/books/{book.Id}", admin);
        await HideInDbAsync(review.Id);

        await using var transaction = await Db.Database.BeginTransactionAsync();
        await new BookRatingService(Db).RecalculateAsync(book.Id, CancellationToken.None);
        await transaction.CommitAsync();

        (await BookRatingInDbAsync(book.Id)).Should().Be((0m, 0));
    }

    [Fact]
    public async Task Edit_WithUnchangedRating_DoesNotRewriteTheBookRow()
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync();
        await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 4, "Cũ"));
        var xminBefore = await BookXminAsync(book.Id);

        await ReadReviewAsync(await PutReviewAsync(buyer.Token, book.Id, 4, "Chỉ đổi nhận xét"), HttpStatusCode.OK);

        (await BookXminAsync(book.Id)).Should().Be(xminBefore);
    }

    [Fact]
    public async Task Recalculate_DoesNotTouchOtherBookColumns_AndAdminPutDoesNotRevertRating()
    {
        var (admin, book, buyer) = await ArrangeVerifiedBuyerAsync(stock: 7);
        await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 3));
        var stockAfterOrder = await StockOfAsync(book.Id);

        var put = await SendAsync(HttpMethod.Put, $"/api/v1/admin/books/{book.Id}", admin, UpdateRequestFor(book, "Tên mới", stockAfterOrder));

        put.StatusCode.Should().Be(HttpStatusCode.OK, await put.Content.ReadAsStringAsync());
        var updated = (await Db.Books.AsNoTracking().SingleAsync(b => b.Id == book.Id));
        updated.Title.Should().Be("Tên mới");
        (updated.AverageRating, updated.ReviewCount).Should().Be((3m, 1));
        (await StockOfAsync(book.Id)).Should().Be(stockAfterOrder);
    }

    // ---- Public list ----

    [Fact]
    public async Task List_HiddenReviews_AreExcludedFromItemsCountAverageAndDistribution()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var buyers = await NewVerifiedBuyersAsync(admin, book.Id, 5);
        var reviews = new List<ReviewResponse>();
        foreach (var (buyer, rating) in buyers.Zip([5, 5, 4, 2, 1]))
        {
            Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
            reviews.Add(await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, rating)));
        }
        await HideInDbAsync(reviews[0].Id); // 5 sao
        await HideInDbAsync(reviews[4].Id); // 1 sao
        await using (var transaction = await Db.Database.BeginTransactionAsync())
        {
            await new BookRatingService(Db).RecalculateAsync(book.Id, CancellationToken.None);
            await transaction.CommitAsync();
        }

        var list = await ReadListAsync(await ListReviewsAsync(book.Id));

        list.Reviews.Items.Select(r => r.Id).Should().BeEquivalentTo(new[] { reviews[1].Id, reviews[2].Id, reviews[3].Id });
        list.Reviews.TotalCount.Should().Be(3);
        list.Summary.ReviewCount.Should().Be(3);
        list.Summary.AverageRating.Should().Be(3.67m); // (5 + 4 + 2) / 3
        list.Summary.Distribution.Should().Equal(new Dictionary<int, int> { [1] = 0, [2] = 1, [3] = 0, [4] = 1, [5] = 1 });
        list.Summary.Distribution.Values.Sum().Should().Be(list.Summary.ReviewCount);
        (await BookRatingInDbAsync(book.Id)).Should().Be((list.Summary.AverageRating, list.Summary.ReviewCount));
    }

    [Fact]
    public async Task List_NoReviews_ReturnsZeroSummaryWithAllFiveBuckets()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);

        var list = await ReadListAsync(await ListReviewsAsync(book.Id));

        list.Reviews.Items.Should().BeEmpty();
        list.Summary.AverageRating.Should().Be(0m);
        list.Summary.Distribution.Keys.Should().Equal(1, 2, 3, 4, 5);
    }

    [Fact]
    public async Task List_NewestFirst_AndPaginates()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var buyers = await NewVerifiedBuyersAsync(admin, book.Id, 5);
        var ids = new List<Guid>();
        foreach (var buyer in buyers)
        {
            Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
            ids.Add((await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 4))).Id);
        }

        var page1 = await ReadListAsync(await ListReviewsAsync(book.Id, "?page=1&pageSize=2"));
        var page3 = await ReadListAsync(await ListReviewsAsync(book.Id, "?page=3&pageSize=2"));
        var defaults = await ReadListAsync(await ListReviewsAsync(book.Id));

        page1.Reviews.Items.Select(r => r.Id).Should().Equal(ids[4], ids[3]);
        page3.Reviews.Items.Select(r => r.Id).Should().Equal(ids[0]);
        page1.Reviews.TotalCount.Should().Be(5);
        page1.Reviews.TotalPages.Should().Be(3);
        defaults.Reviews.PageSize.Should().Be(20);
    }

    [Fact]
    public async Task List_SortByRating_OrdersByRatingThenNewest_WithStablePagesAndNoDuplicates()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var buyers = await NewVerifiedBuyersAsync(admin, book.Id, 6);
        var ratings = new[] { 3, 5, 3, 5, 1, 4 };
        var created = new List<ReviewResponse>();
        foreach (var (buyer, rating) in buyers.Zip(ratings))
        {
            Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
            created.Add(await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, rating)));
        }
        // 5 sao (mới trước): #3, #1; 4 sao: #5; 3 sao: #2, #0; 1 sao: #4.
        var expected = new[] { 3, 1, 5, 2, 0, 4 }.Select(i => created[i].Id).ToList();

        var seen = new List<Guid>();
        for (var page = 1; page <= 3; page++)
            seen.AddRange((await ReadListAsync(await ListReviewsAsync(book.Id, $"?sort=rating&page={page}&pageSize=2")))
                .Reviews.Items.Select(r => r.Id));

        seen.Should().Equal(expected);
        seen.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task List_SortByRating_TiesWithSameTimestampAreOrderedById()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var buyers = await NewVerifiedBuyersAsync(admin, book.Id, 4);
        foreach (var buyer in buyers) // FakeClock không đổi nên mọi review cùng CreatedAt
            await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 4));

        var seen = new List<Guid>();
        for (var page = 1; page <= 4; page++)
            seen.AddRange((await ReadListAsync(await ListReviewsAsync(book.Id, $"?sort=rating&page={page}&pageSize=1")))
                .Reviews.Items.Select(r => r.Id));

        seen.Should().OnlyHaveUniqueItems().And.HaveCount(4).And.BeInAscendingOrder();
    }

    [Fact]
    public async Task List_SortNewestIsTheDefault_AndSortIsCaseInsensitive()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var buyers = await NewVerifiedBuyersAsync(admin, book.Id, 2);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
        await ReadReviewAsync(await PostReviewAsync(buyers[0].Token, book.Id, 1));
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
        var newest = await ReadReviewAsync(await PostReviewAsync(buyers[1].Token, book.Id, 5));

        (await ReadListAsync(await ListReviewsAsync(book.Id))).Reviews.Items[0].Id.Should().Be(newest.Id);
        (await ReadListAsync(await ListReviewsAsync(book.Id, "?sort=NEWEST"))).Reviews.Items[0].Id.Should().Be(newest.Id);
    }

    [Theory]
    [InlineData("?sort=oldest")]
    [InlineData("?sort=bogus")]
    public async Task List_UnknownSort_Returns400(string query)
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);

        (await ListReviewsAsync(book.Id, query)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("?pageSize=101")]
    [InlineData("?pageSize=0")]
    [InlineData("?page=0")]
    public async Task List_PaginationOutOfBounds_Returns400(string query)
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);

        (await ListReviewsAsync(book.Id, query)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task List_NeverExposesEmailOrUserId()
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync("secret.reader@example.com");
        await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 5, "Hay"));
        var userId = await Db.Users.AsNoTracking().Where(u => u.Email == buyer.Email).Select(u => u.Id).SingleAsync();

        var list = await ListReviewsAsync(book.Id);
        var raw = await list.Content.ReadAsStringAsync();
        var created = await ReadReviewRawAsync(buyer.Token, book.Id);

        raw.Should().NotContainEquivalentOf("secret.reader").And.NotContainEquivalentOf("email").And.NotContain(userId.ToString());
        created.Should().NotContainEquivalentOf("secret.reader").And.NotContain(userId.ToString());
        raw.Should().Contain("Nguyễn An");
    }

    private async Task<string> ReadReviewRawAsync(string token, Guid bookId)
    {
        await DeleteReviewAsync(token, bookId);
        return await (await PostReviewAsync(token, bookId, 5, "Hay")).Content.ReadAsStringAsync();
    }

    // ---- Cache ----

    [Fact]
    public async Task Writes_InvalidateBookCacheAfterCommit_AndRejectedWritesDoNot()
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync();
        var stranger = await NewCustomerAsync("stranger@example.com");
        var baseline = Spy.BooksInvalidations;

        await PostReviewAsync(stranger.Token, book.Id); // 403
        await PostReviewAsync(buyer.Token, book.Id, 0); // 400
        Spy.BooksInvalidations.Should().Be(baseline);

        await PostReviewAsync(buyer.Token, book.Id, 4);
        Spy.BooksInvalidations.Should().Be(baseline + 1);
        await PutReviewAsync(buyer.Token, book.Id, 5);
        Spy.BooksInvalidations.Should().Be(baseline + 2);
        await DeleteReviewAsync(buyer.Token, book.Id);
        Spy.BooksInvalidations.Should().Be(baseline + 3);
        await PostReviewAsync(buyer.Token, book.Id, 4); // một review mới
        await PostReviewAsync(buyer.Token, book.Id, 4); // 409
        Spy.BooksInvalidations.Should().Be(baseline + 4);
    }

    internal static BookRequest UpdateRequestFor(BookDetailResponse book, string title, int stock) =>
        new(title, null, null, book.Description, book.Price, book.DiscountPrice, stock, book.PublishedYear, book.Pages,
            book.Category.Id, book.Publisher.Id, book.Authors.Select(a => a.Id).ToList(), book.IsDiscontinued);
}
