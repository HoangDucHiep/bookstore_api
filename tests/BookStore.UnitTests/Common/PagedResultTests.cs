using BookStore.Application.Common.Models;
using FluentAssertions;

namespace BookStore.UnitTests.Common;

public class PagedResultTests
{
    [Theory]
    [InlineData(0, 20, 0)]
    [InlineData(1, 20, 1)]
    [InlineData(20, 20, 1)]
    [InlineData(21, 20, 2)]
    public void TotalPages_RoundsUp(int total, int pageSize, int expected)
    {
        var result = new PagedResult<int>([], 1, pageSize, total);

        result.TotalPages.Should().Be(expected);
    }

    [Fact]
    public void TotalPages_PageSizeZero_ReturnsZeroInsteadOfOverflowing()
    {
        new PagedResult<int>([], 1, 0, 10).TotalPages.Should().Be(0);
    }
}
