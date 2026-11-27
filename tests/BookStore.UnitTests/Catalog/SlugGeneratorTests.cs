using BookStore.Application.Catalog;
using FluentAssertions;

namespace BookStore.UnitTests.Catalog;

public class SlugGeneratorTests
{
    [Theory]
    [InlineData("Văn học", "van-hoc")]
    [InlineData("Đời sống & Gia đình", "doi-song-gia-dinh")]
    [InlineData("  Lập trình C# / .NET 10  ", "lap-trinh-c-net-10")]
    [InlineData("Tiểu thuyết 2026", "tieu-thuyet-2026")]
    [InlineData("!!!", "")]
    public void FromName_GeneratesExpectedSlug(string input, string expected) =>
        SlugGenerator.FromName(input).Should().Be(expected);
}
