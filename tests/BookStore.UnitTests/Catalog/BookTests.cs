using BookStore.Domain.Catalog;
using BookStore.Domain.Common;
using FluentAssertions;

namespace BookStore.UnitTests.Catalog;

public class BookTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Category = Guid.NewGuid();
    private static readonly Guid Publisher = Guid.NewGuid();

    private static Book NewBook(decimal price = 100_000, decimal? discount = null, int stock = 5, params Guid[] authors) =>
        Book.Create("  Dế Mèn  ", "De-Men", " 978-604 ", "  mô tả ", price, discount, stock, 2020, 200,
            Category, Publisher, false, authors.Length == 0 ? [Guid.NewGuid()] : authors, Now);

    [Fact]
    public void Create_NormalizesFieldsAndSetsDefaults()
    {
        var book = NewBook();

        book.Title.Should().Be("Dế Mèn");
        book.Slug.Should().Be("de-men");
        book.Description.Should().Be("mô tả");
        book.AverageRating.Should().Be(0);
        book.ReviewCount.Should().Be(0);
        book.SoldCount.Should().Be(0);
        book.IsDeleted.Should().BeFalse();
        book.CreatedAt.Should().Be(Now);
    }

    [Fact]
    public void SellingPrice_WithoutDiscount_IsPrice() =>
        NewBook(price: 100_000).SellingPrice.Should().Be(100_000);

    [Fact]
    public void SellingPrice_WithDiscount_IsDiscountPrice() =>
        NewBook(price: 100_000, discount: 80_000).SellingPrice.Should().Be(80_000);

    [Fact]
    public void SellingPrice_WithZeroDiscount_IsZero() =>
        NewBook(price: 100_000, discount: 0).SellingPrice.Should().Be(0);

    [Theory]
    [InlineData(100_000, 100_000)]
    [InlineData(100_000, 150_000)]
    [InlineData(100_000, -1)]
    public void Create_InvalidDiscountPrice_Throws(decimal price, decimal discount)
    {
        var act = () => NewBook(price, discount);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_NonWholeVndAmounts_Throws()
    {
        ((Action)(() => NewBook(price: 100_000.5m))).Should().Throw<DomainException>();
        ((Action)(() => NewBook(price: 100_000, discount: 50_000.5m))).Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_NegativePriceOrStock_Throws()
    {
        ((Action)(() => NewBook(price: -1))).Should().Throw<DomainException>();
        ((Action)(() => NewBook(stock: -1))).Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_WithoutAuthors_Throws()
    {
        var act = () => Book.Create("A", "a", null, null, 1, null, 0, null, null, Category, Publisher, false, [], Now);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Update_ReplacesAuthorsWithoutDuplicates()
    {
        var a1 = Guid.NewGuid();
        var a2 = Guid.NewGuid();
        var a3 = Guid.NewGuid();
        var book = NewBook(authors: [a1, a2]);

        book.Update("Dế Mèn", "de-men", null, null, 1, null, 0, null, null, Category, Publisher, true, [a2, a3, a3], Now.AddHours(1));

        book.BookAuthors.Select(ba => ba.AuthorId).Should().BeEquivalentTo([a2, a3]);
        book.IsDiscontinued.Should().BeTrue();
        book.UpdatedAt.Should().Be(Now.AddHours(1));
    }

    [Fact]
    public void Delete_MarksDeletedOnce()
    {
        var book = NewBook();

        book.Delete(Now.AddMinutes(1));

        book.IsDeleted.Should().BeTrue();
        book.DeletedAt.Should().Be(Now.AddMinutes(1));
        ((Action)(() => book.Delete(Now))).Should().Throw<DomainException>();
    }
}
