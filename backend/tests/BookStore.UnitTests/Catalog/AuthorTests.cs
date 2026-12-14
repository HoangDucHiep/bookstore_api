using BookStore.Domain.Catalog;
using BookStore.Domain.Common;
using FluentAssertions;

namespace BookStore.UnitTests.Catalog;

public class AuthorTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_TrimsNameAndNormalizesBlankBioToNull()
    {
        var author = Author.Create("  Nguyễn Nhật Ánh  ", "   ", Now);

        author.Name.Should().Be("Nguyễn Nhật Ánh");
        author.Bio.Should().BeNull();
        author.CreatedAt.Should().Be(Now);
        author.UpdatedAt.Should().Be(Now);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankName_ThrowsDomainException(string blank)
    {
        var act = () => Author.Create(blank, "Tiểu sử", Now);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Update_TrimsFieldsAndUpdatesTimestamp()
    {
        var author = Author.Create("Nguyễn Nhật Ánh", null, Now);
        var later = Now.AddMinutes(5);

        author.Update("  Nam Cao  ", "  Nhà văn hiện thực  ", later);

        author.Name.Should().Be("Nam Cao");
        author.Bio.Should().Be("Nhà văn hiện thực");
        author.CreatedAt.Should().Be(Now);
        author.UpdatedAt.Should().Be(later);
    }
}
