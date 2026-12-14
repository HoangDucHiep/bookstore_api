using BookStore.Domain.Common;
using BookStore.Domain.Reviews;
using FluentAssertions;

namespace BookStore.UnitTests.Reviews;

public class ReviewTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 3, 0, 0, DateTimeKind.Utc);

    private static Review NewReview(int rating = 4, string? content = "Hay", string? title = null) =>
        Review.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), rating, title, content, Now);

    [Fact]
    public void Create_ValidInput_TrimsTextAndStartsVisible()
    {
        var orderId = Guid.NewGuid();
        var review = Review.Create(Guid.NewGuid(), Guid.NewGuid(), orderId, 5, "  Đáng đọc  ", "  Rất hay  ", Now);

        review.Rating.Should().Be(5);
        review.Title.Should().Be("Đáng đọc");
        review.Content.Should().Be("Rất hay");
        review.OrderId.Should().Be(orderId);
        review.Status.Should().Be(ReviewStatus.Visible);
        review.CreatedAt.Should().Be(Now);
        review.UpdatedAt.Should().Be(Now);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankTitleOrContent_IsStoredAsNull(string? text)
    {
        var review = NewReview(3, text, text);

        review.Title.Should().BeNull();
        review.Content.Should().BeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(-1)]
    public void Create_RatingOutOfRange_Throws(int rating)
    {
        var act = () => NewReview(rating);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_ContentLongerThanMax_Throws()
    {
        var act = () => NewReview(4, new string('a', Review.ContentMaxLength + 1));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_TitleLongerThanMax_Throws()
    {
        var act = () => NewReview(4, null, new string('a', Review.TitleMaxLength + 1));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_TextExactlyMax_IsAccepted()
    {
        var review = NewReview(4, new string('a', Review.ContentMaxLength), new string('b', Review.TitleMaxLength));

        review.Content!.Length.Should().Be(Review.ContentMaxLength);
        review.Title!.Length.Should().Be(Review.TitleMaxLength);
    }

    [Fact]
    public void Create_EmptyIds_Throws()
    {
        var noUser = () => Review.Create(Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), 4, null, null, Now);
        var noBook = () => Review.Create(Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), 4, null, null, Now);
        var noOrder = () => Review.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, 4, null, null, Now);
        noUser.Should().Throw<DomainException>();
        noBook.Should().Throw<DomainException>();
        noOrder.Should().Throw<DomainException>();
    }

    [Fact]
    public void Edit_Visible_UpdatesFieldsAndTimestamp()
    {
        var review = NewReview();
        var orderId = review.OrderId;
        var later = Now.AddHours(1);

        review.Edit(2, " Thất vọng ", " Tệ ", later);

        review.Rating.Should().Be(2);
        review.Title.Should().Be("Thất vọng");
        review.Content.Should().Be("Tệ");
        review.OrderId.Should().Be(orderId);
        review.CreatedAt.Should().Be(Now);
        review.UpdatedAt.Should().Be(later);
    }

    [Fact]
    public void Edit_Hidden_Throws_AndKeepsOldValues()
    {
        var review = NewReview(4, "Hay");
        review.SetStatus(ReviewStatus.Hidden, Now);

        var act = () => review.Edit(1, null, "Đổi", Now);

        act.Should().Throw<DomainException>();
        review.Rating.Should().Be(4);
        review.Content.Should().Be("Hay");
    }

    [Fact]
    public void Edit_AfterUnhide_IsAllowedAgain()
    {
        var review = NewReview();
        review.SetStatus(ReviewStatus.Hidden, Now);
        review.SetStatus(ReviewStatus.Visible, Now);

        review.Edit(1, null, null, Now);

        review.Rating.Should().Be(1);
    }

    [Fact]
    public void Edit_InvalidRating_Throws()
    {
        var act = () => NewReview().Edit(9, null, null, Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void SetStatus_UndefinedValue_Throws()
    {
        var act = () => NewReview().SetStatus((ReviewStatus)99, Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void EnsureCanDelete_Hidden_Throws_AndVisibleIsAllowed()
    {
        var review = NewReview();
        review.EnsureCanDelete();

        review.SetStatus(ReviewStatus.Hidden, Now);

        var act = review.EnsureCanDelete;
        act.Should().Throw<DomainException>();
    }
}
