using System.Net;
using System.Net.Http.Json;
using System.Text;
using BookStore.Application.Reviews;
using BookStore.Domain.Reviews;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Reviews;

[Collection(PostgresCollection.Name)]
public class AdminReviewModerationTests(PostgresFixture postgres) : ReviewTestBase(postgres)
{
    private static string VisibilityUrl(Guid reviewId) => $"/api/v1/admin/reviews/{reviewId}/visibility";

    private Task<HttpResponseMessage> PutVisibilityAsync(string? token, Guid reviewId, bool? isHidden) =>
        SendAsync(HttpMethod.Put, VisibilityUrl(reviewId), token, new SetReviewVisibilityRequest(isHidden switch { true => ReviewStatus.Hidden, false => ReviewStatus.Visible, null => null }));

    [Fact]
    public async Task SetVisibility_HideAndUnhide_RecalculatesRatingAndFiltersPublicList()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var buyers = await NewVerifiedBuyersAsync(admin, book.Id, 2);
        var visibleReview = await ReadReviewAsync(await PostReviewAsync(buyers[0].Token, book.Id, 5, "Tốt"));
        var targetReview = await ReadReviewAsync(await PostReviewAsync(buyers[1].Token, book.Id, 1, "Vi phạm"));
        (await BookRatingInDbAsync(book.Id)).Should().Be((3m, 2));

        Clock.UtcNow = Clock.UtcNow.AddMinutes(5);
        var hideResponse = await PutVisibilityAsync(admin, targetReview.Id, true);

        hideResponse.StatusCode.Should().Be(HttpStatusCode.OK, await hideResponse.Content.ReadAsStringAsync());
        var hiddenDto = (await hideResponse.Content.ReadFromJsonAsync<AdminReviewResponse>())!;
        hiddenDto.Id.Should().Be(targetReview.Id);
        hiddenDto.BookId.Should().Be(book.Id);
        hiddenDto.Status.Should().Be(ReviewStatus.Hidden);
        hiddenDto.UpdatedAt.Should().Be(Clock.UtcNow);
        (await BookRatingInDbAsync(book.Id)).Should().Be((5m, 1));

        var publicAfterHide = await ReadListAsync(await ListReviewsAsync(book.Id));
        publicAfterHide.Reviews.Items.Select(r => r.Id).Should().Equal(visibleReview.Id);
        publicAfterHide.Reviews.TotalCount.Should().Be(1);
        publicAfterHide.Summary.ReviewCount.Should().Be(1);
        publicAfterHide.Summary.AverageRating.Should().Be(5m);
        publicAfterHide.Summary.Distribution[1].Should().Be(0);
        publicAfterHide.Summary.Distribution[5].Should().Be(1);

        var mine = (await (await GetMineAsync(buyers[1].Token, book.Id)).Content.ReadFromJsonAsync<MyReviewResponse>())!;
        mine.Status.Should().Be(ReviewStatus.Hidden);
        (await PutReviewAsync(buyers[1].Token, book.Id, 5)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await DeleteReviewAsync(buyers[1].Token, book.Id)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        Clock.UtcNow = Clock.UtcNow.AddMinutes(5);
        var unhideResponse = await PutVisibilityAsync(admin, targetReview.Id, false);

        unhideResponse.StatusCode.Should().Be(HttpStatusCode.OK, await unhideResponse.Content.ReadAsStringAsync());
        var unhiddenDto = (await unhideResponse.Content.ReadFromJsonAsync<AdminReviewResponse>())!;
        unhiddenDto.Status.Should().Be(ReviewStatus.Visible);
        unhiddenDto.UpdatedAt.Should().Be(Clock.UtcNow);
        (await BookRatingInDbAsync(book.Id)).Should().Be((3m, 2));

        var publicAfterUnhide = await ReadListAsync(await ListReviewsAsync(book.Id));
        publicAfterUnhide.Reviews.Items.Select(r => r.Id).Should().BeEquivalentTo(new[] { visibleReview.Id, targetReview.Id });
        publicAfterUnhide.Summary.ReviewCount.Should().Be(2);
        publicAfterUnhide.Summary.AverageRating.Should().Be(3m);
    }

    [Fact]
    public async Task SetVisibility_HidingOnlyReview_ResetsBookRatingToZero()
    {
        var (admin, book, buyer) = await ArrangeVerifiedBuyerAsync();
        var review = await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 4));
        (await BookRatingInDbAsync(book.Id)).Should().Be((4m, 1));

        (await PutVisibilityAsync(admin, review.Id, true)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await BookRatingInDbAsync(book.Id)).Should().Be((0m, 0));
        var list = await ReadListAsync(await ListReviewsAsync(book.Id));
        list.Reviews.Items.Should().BeEmpty();
        list.Reviews.TotalCount.Should().Be(0);
        list.Summary.AverageRating.Should().Be(0m);
        list.Summary.ReviewCount.Should().Be(0);
    }

    [Fact]
    public async Task SetVisibility_UnauthenticatedOrCustomer_IsRejected_AndReviewUnchanged()
    {
        var (_, book, buyer) = await ArrangeVerifiedBuyerAsync();
        var review = await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 5));

        (await PutVisibilityAsync(null, review.Id, true)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await PutVisibilityAsync(buyer.Token, review.Id, true)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await Db.Reviews.AsNoTracking().SingleAsync(r => r.Id == review.Id)).Status.Should().Be(ReviewStatus.Visible);
        (await BookRatingInDbAsync(book.Id)).Should().Be((5m, 1));
    }

    [Fact]
    public async Task SetVisibility_UnknownReview_Returns404()
    {
        var admin = await LoginAsAdminAsync();

        var response = await PutVisibilityAsync(admin, Guid.NewGuid(), true);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SetVisibility_MissingIsHidden_Returns400()
    {
        var (admin, book, buyer) = await ArrangeVerifiedBuyerAsync();
        var review = await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 5));
        using var request = new HttpRequestMessage(HttpMethod.Put, VisibilityUrl(review.Id));
        request.Headers.Authorization = new("Bearer", admin);
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");

        var response = await Client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Db.Reviews.AsNoTracking().SingleAsync(r => r.Id == review.Id)).Status.Should().Be(ReviewStatus.Visible);
    }

    [Fact]
    public async Task SetVisibility_IdempotentCall_Returns200AndDoesNotRewriteBookRow()
    {
        var (admin, book, buyer) = await ArrangeVerifiedBuyerAsync();
        var review = await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 5));
        (await PutVisibilityAsync(admin, review.Id, true)).StatusCode.Should().Be(HttpStatusCode.OK);
        var xminAfterHide = await BookXminAsync(book.Id);

        var repeatHide = await PutVisibilityAsync(admin, review.Id, true);

        repeatHide.StatusCode.Should().Be(HttpStatusCode.OK);
        (await BookXminAsync(book.Id)).Should().Be(xminAfterHide);
        (await BookRatingInDbAsync(book.Id)).Should().Be((0m, 0));
    }

    [Fact]
    public async Task SetVisibility_SoftDeletedBook_StillRecalculatesBookRating()
    {
        var (admin, book, buyer) = await ArrangeVerifiedBuyerAsync();
        var review = await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 5));
        (await SendAsync(HttpMethod.Delete, $"/api/v1/admin/books/{book.Id}", admin)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var hideResponse = await PutVisibilityAsync(admin, review.Id, true);

        hideResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        (await BookRatingInDbAsync(book.Id)).Should().Be((0m, 0));

        var unhideResponse = await PutVisibilityAsync(admin, review.Id, false);
        unhideResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        (await BookRatingInDbAsync(book.Id)).Should().Be((5m, 1));
    }

    [Fact]
    public async Task SetVisibility_InvalidatesBookCacheAfterCommit_AndRejectedCallsDoNot()
    {
        var (admin, book, buyer) = await ArrangeVerifiedBuyerAsync();
        var review = await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 5));
        var baseline = Spy.BooksInvalidations;

        await PutVisibilityAsync(null, review.Id, true);          // 401
        await PutVisibilityAsync(buyer.Token, review.Id, true);   // 403
        await PutVisibilityAsync(admin, Guid.NewGuid(), true);    // 404
        await PutVisibilityAsync(admin, review.Id, null);         // 400
        Spy.BooksInvalidations.Should().Be(baseline);

        (await PutVisibilityAsync(admin, review.Id, true)).StatusCode.Should().Be(HttpStatusCode.OK);
        Spy.BooksInvalidations.Should().Be(baseline + 1);

        (await PutVisibilityAsync(admin, review.Id, false)).StatusCode.Should().Be(HttpStatusCode.OK);
        Spy.BooksInvalidations.Should().Be(baseline + 2);
    }

    [Fact]
    public async Task SetVisibility_InParallelWithReviewWrites_LeavesAggregateConsistent()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 100);
        var buyers = await NewVerifiedBuyersAsync(admin, book.Id, 10);
        var seeded = new List<ReviewResponse>();
        foreach (var (buyer, i) in buyers.Take(5).Select((b, i) => (b, i)))
            seeded.Add(await ReadReviewAsync(await PostReviewAsync(buyer.Token, book.Id, 1 + i % 5)));

        // Admin ẩn 3 review đầu trong khi 5 buyer còn lại đồng thời tạo review mới trên cùng sách.
        var tasks = new List<Task<HttpResponseMessage>>();
        tasks.AddRange(seeded.Take(3).Select(r => PutVisibilityAsync(admin, r.Id, true)));
        tasks.AddRange(buyers.Skip(5).Select((b, i) => PostReviewAsync(b.Token, book.Id, 1 + i % 5)));

        var responses = await Task.WhenAll(tasks);

        responses.Should().OnlyContain(r => (int)r.StatusCode < 300);
        var stored = await BookRatingInDbAsync(book.Id);
        stored.Should().Be(await FreshAggregateAsync(book.Id));
        stored.Count.Should().Be(7); // 2 review cũ giữ nguyên + 5 review mới
    }
}
