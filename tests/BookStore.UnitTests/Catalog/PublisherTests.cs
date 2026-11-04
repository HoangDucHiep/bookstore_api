using BookStore.Domain.Catalog;
using BookStore.Domain.Common;
using FluentAssertions;

namespace BookStore.UnitTests.Catalog;

public class PublisherTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_TrimsNameAndSetsTimestamps()
    {
        var publisher = Publisher.Create("  NXB Trẻ  ", Now);

        publisher.Name.Should().Be("NXB Trẻ");
        publisher.CreatedAt.Should().Be(Now);
        publisher.UpdatedAt.Should().Be(Now);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankName_ThrowsDomainException(string blank)
    {
        var act = () => Publisher.Create(blank, Now);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Update_TrimsNameAndUpdatesTimestamp()
    {
        var publisher = Publisher.Create("NXB Trẻ", Now);
        var later = Now.AddMinutes(5);

        publisher.Update("  NXB Kim Đồng  ", later);

        publisher.Name.Should().Be("NXB Kim Đồng");
        publisher.CreatedAt.Should().Be(Now);
        publisher.UpdatedAt.Should().Be(later);
    }
}
