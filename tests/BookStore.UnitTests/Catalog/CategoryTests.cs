using BookStore.Domain.Catalog;
using BookStore.Domain.Common;
using FluentAssertions;

namespace BookStore.UnitTests.Catalog;

public class CategoryTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_TrimsNameAndNormalizesSlug()
    {
        var category = Category.Create("  Văn học  ", "  Van-Hoc  ", null, Now);

        category.Name.Should().Be("Văn học");
        category.Slug.Should().Be("van-hoc");
        category.ParentId.Should().BeNull();
        category.CreatedAt.Should().Be(Now);
        category.UpdatedAt.Should().Be(Now);
    }

    [Theory]
    [InlineData("", "van-hoc")]
    [InlineData("   ", "van-hoc")]
    [InlineData("Văn học", "")]
    [InlineData("Văn học", "   ")]
    public void Create_BlankNameOrSlug_ThrowsDomainException(string name, string slug)
    {
        var act = () => Category.Create(name, slug, null, Now);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Update_ChangesFieldsAndUpdatedAt()
    {
        var category = Category.Create("Văn học", "van-hoc", null, Now);
        var parentId = Guid.NewGuid();
        var later = Now.AddMinutes(5);

        category.Update(" Tiểu thuyết ", " Tieu-Thuyet ", parentId, later);

        category.Name.Should().Be("Tiểu thuyết");
        category.Slug.Should().Be("tieu-thuyet");
        category.ParentId.Should().Be(parentId);
        category.CreatedAt.Should().Be(Now);
        category.UpdatedAt.Should().Be(later);
    }

    [Fact]
    public void Update_SelfParent_ThrowsDomainException()
    {
        var category = Category.Create("Văn học", "van-hoc", null, Now);

        var act = () => category.Update("Văn học", "van-hoc", category.Id, Now.AddMinutes(1));

        act.Should().Throw<DomainException>();
    }
}
