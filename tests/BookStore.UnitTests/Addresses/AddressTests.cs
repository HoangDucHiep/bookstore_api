using BookStore.Domain.Common;
using BookStore.Domain.Users;
using FluentAssertions;

namespace BookStore.UnitTests.Addresses;

public class AddressTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    private static Address NewAddress(bool isDefault = false) =>
        Address.Create(Guid.NewGuid(), " An ", "0901234567", "Hà Nội", "Cầu Giấy", "Dịch Vọng", "1 Xuân Thủy", isDefault, Now);

    [Fact]
    public void Create_TrimsFieldsAndKeepsDefaultFlag()
    {
        var address = NewAddress(isDefault: true);

        address.ReceiverName.Should().Be("An");
        address.IsDefault.Should().BeTrue();
        address.CreatedAt.Should().Be(Now);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Update_BlankField_ThrowsDomainException(string blank)
    {
        var address = NewAddress();

        var act = () => address.Update(blank, "0901234567", "Hà Nội", "Cầu Giấy", "Dịch Vọng", "1 Xuân Thủy");

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Update_DoesNotChangeDefaultFlag()
    {
        var address = NewAddress(isDefault: true);

        address.Update("Bình", "0901234567", "Hà Nội", "Cầu Giấy", "Dịch Vọng", "2 Xuân Thủy");

        address.IsDefault.Should().BeTrue();
        address.Street.Should().Be("2 Xuân Thủy");
    }

    [Fact]
    public void MakeDefault_ThenClearDefault_TogglesFlag()
    {
        var address = NewAddress();

        address.MakeDefault();
        address.IsDefault.Should().BeTrue();
        address.ClearDefault();
        address.IsDefault.Should().BeFalse();
    }
}
