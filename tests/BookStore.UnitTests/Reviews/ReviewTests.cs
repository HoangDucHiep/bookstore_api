using BookStore.Domain.Common;
using BookStore.Domain.Reviews;
using FluentAssertions;

namespace BookStore.UnitTests.Reviews;

public class ReviewTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 3, 0, 0, DateTimeKind.Utc);

    private static Review NewReview(int rating = 4, string? comment = "Hay") =>
        Review.Create(Guid.NewGuid(), Guid.NewGuid(), rating, comment, Now);

    [Fact]
    public void Create_ValidInput_TrimsCommentAndStartsVisible()
    {
        var review = NewReview(5, "  Rất hay  ");

        review.Rating.Should().Be(5);
        review.Comment.Should().Be("Rất hay");
        review.IsHidden.Should().BeFalse();
        review.CreatedAt.Should().Be(Now);
        review.UpdatedAt.Should().Be(Now);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankComment_IsStoredAsNull(string? comment) =>
        NewReview(3, comment).Comment.Should().BeNull();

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
    public void Create_CommentLongerThanMax_Throws()
    {
        var act = () => NewReview(4, new string('a', Review.CommentMaxLength + 1));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_CommentExactlyMax_IsAccepted() =>
        NewReview(4, new string('a', Review.CommentMaxLength)).Comment!.Length.Should().Be(Review.CommentMaxLength);

    [Fact]
    public void Create_EmptyIds_Throws()
    {
        var noUser = () => Review.Create(Guid.Empty, Guid.NewGuid(), 4, null, Now);
        var noBook = () => Review.Create(Guid.NewGuid(), Guid.Empty, 4, null, Now);
        noUser.Should().Throw<DomainException>();
        noBook.Should().Throw<DomainException>();
    }

    [Fact]
    public void Edit_Visible_UpdatesFieldsAndTimestamp()
    {
        var review = NewReview();
        var later = Now.AddHours(1);

        review.Edit(2, " Tệ ", later);

        review.Rating.Should().Be(2);
        review.Comment.Should().Be("Tệ");
        review.CreatedAt.Should().Be(Now);
        review.UpdatedAt.Should().Be(later);
    }

    [Fact]
    public void Edit_Hidden_Throws_AndKeepsOldValues()
    {
        var review = NewReview(4, "Hay");
        review.SetHidden(true, Now);

        var act = () => review.Edit(1, "Đổi", Now);

        act.Should().Throw<DomainException>();
        review.Rating.Should().Be(4);
        review.Comment.Should().Be("Hay");
    }

    [Fact]
    public void Edit_AfterUnhide_IsAllowedAgain()
    {
        var review = NewReview();
        review.SetHidden(true, Now);
        review.SetHidden(false, Now);

        review.Edit(1, null, Now);

        review.Rating.Should().Be(1);
    }

    [Fact]
    public void Edit_InvalidRating_Throws()
    {
        var act = () => NewReview().Edit(9, null, Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void EnsureCanDelete_Hidden_Throws_AndVisibleIsAllowed()
    {
        var review = NewReview();
        review.EnsureCanDelete();

        review.SetHidden(true, Now);

        var act = review.EnsureCanDelete;
        act.Should().Throw<DomainException>();
    }
}
