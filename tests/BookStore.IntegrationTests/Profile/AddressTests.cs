using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Addresses;
using BookStore.Application.Common.Models;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Profile;

[Collection(PostgresCollection.Name)]
public class AddressTests(PostgresFixture postgres) : ProfileAndAddressTestBase(postgres)
{
    [Fact]
    public async Task List_WithoutToken_Returns401()
    {
        (await Client.GetAsync(Addresses)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Create_ReturnsCreatedWithLocation()
    {
        var login = await SignUpAndLoginAsync("an@example.com");

        var response = await SendAsync(HttpMethod.Post, Addresses, login.AccessToken, NewAddress());

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = (await response.Content.ReadFromJsonAsync<AddressResponse>())!;
        response.Headers.Location!.ToString().Should().EndWith($"{Addresses}/{body.Id}");
    }

    [Fact]
    public async Task Create_LocationHeader_ResolvesToTheCreatedAddress()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        var created = await SendAsync(HttpMethod.Post, Addresses, login.AccessToken, NewAddress());

        var response = await SendAsync(HttpMethod.Get, created.Headers.Location!.ToString(), login.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = (await response.Content.ReadFromJsonAsync<AddressResponse>())!;
        body.AddressLine.Should().Be("1 Xuân Thủy");
    }

    [Fact]
    public async Task Get_OtherUsersAddress_Returns404()
    {
        var an = await SignUpAndLoginAsync("an@example.com");
        var binh = await SignUpAndLoginAsync("binh@example.com");
        var anAddress = await CreateAddressAsync(an.AccessToken);

        (await SendAsync(HttpMethod.Get, $"{Addresses}/{anAddress.Id}", binh.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Get, $"{Addresses}/{Guid.NewGuid()}", an.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Create_FirstAddress_BecomesDefaultEvenWhenNotRequested()
    {
        var login = await SignUpAndLoginAsync("an@example.com");

        var first = await CreateAddressAsync(login.AccessToken, isDefault: false);

        first.IsDefault.Should().BeTrue();
    }

    [Fact]
    public async Task Create_SecondAddress_DoesNotStealDefault()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        var first = await CreateAddressAsync(login.AccessToken);

        var second = await CreateLaterAsync(login.AccessToken, "2 Xuân Thủy");

        second.IsDefault.Should().BeFalse();
        (await ListAddressesAsync(login.AccessToken)).Single(a => a.IsDefault).Id.Should().Be(first.Id);
    }

    [Fact]
    public async Task Create_WithIsDefault_SwitchesDefault()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        await CreateAddressAsync(login.AccessToken);

        var second = await CreateLaterAsync(login.AccessToken, "2 Xuân Thủy", isDefault: true);

        var defaults = (await ListAddressesAsync(login.AccessToken)).Where(a => a.IsDefault).ToList();
        defaults.Should().ContainSingle().Which.Id.Should().Be(second.Id);
    }

    [Fact]
    public async Task Create_InvalidRequest_Returns400()
    {
        var login = await SignUpAndLoginAsync("an@example.com");

        var response = await SendAsync(HttpMethod.Post, Addresses, login.AccessToken,
            new AddressRequest("", "123", "", "", "", false));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Update_ChangesFields()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        var address = await CreateAddressAsync(login.AccessToken);

        var response = await SendAsync(HttpMethod.Put, $"{Addresses}/{address.Id}", login.AccessToken,
            NewAddress("99 Đường Mới") with { ReceiverName = "Bình" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var stored = await Db.Addresses.AsNoTracking().SingleAsync();
        stored.AddressLine.Should().Be("99 Đường Mới");
        stored.ReceiverName.Should().Be("Bình");
        stored.IsDefault.Should().BeTrue();
    }

    [Fact]
    public async Task Update_WithIsDefault_SwitchesDefault()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        await CreateAddressAsync(login.AccessToken);
        var second = await CreateLaterAsync(login.AccessToken, "2 Xuân Thủy");

        var response = await SendAsync(HttpMethod.Put, $"{Addresses}/{second.Id}", login.AccessToken,
            NewAddress("2 Xuân Thủy", isDefault: true));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ListAddressesAsync(login.AccessToken)).Where(a => a.IsDefault).Should().ContainSingle()
            .Which.Id.Should().Be(second.Id);
    }

    [Fact]
    public async Task SetDefault_SwitchesDefaultAndReturns204()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        await CreateAddressAsync(login.AccessToken);
        var second = await CreateLaterAsync(login.AccessToken, "2 Xuân Thủy");

        var response = await SendAsync(HttpMethod.Put, $"{Addresses}/{second.Id}/default", login.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Db.Addresses.AsNoTracking().Where(a => a.IsDefault).ToListAsync()).Should().ContainSingle()
            .Which.Id.Should().Be(second.Id);
    }

    [Fact]
    public async Task Delete_ReturnsNoContentAndRemoves()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        var address = await CreateAddressAsync(login.AccessToken);

        var response = await SendAsync(HttpMethod.Delete, $"{Addresses}/{address.Id}", login.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Db.Addresses.AsNoTracking().CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Delete_DefaultAddress_PromotesMostRecentRemaining()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        var first = await CreateAddressAsync(login.AccessToken);
        await CreateLaterAsync(login.AccessToken, "2 Xuân Thủy");
        var third = await CreateLaterAsync(login.AccessToken, "3 Xuân Thủy");

        (await SendAsync(HttpMethod.Delete, $"{Addresses}/{first.Id}", login.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await Db.Addresses.AsNoTracking().Where(a => a.IsDefault).ToListAsync()).Should().ContainSingle()
            .Which.Id.Should().Be(third.Id);
    }

    [Fact]
    public async Task Delete_NonDefaultAddress_KeepsDefault()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        var first = await CreateAddressAsync(login.AccessToken);
        var second = await CreateLaterAsync(login.AccessToken, "2 Xuân Thủy");

        await SendAsync(HttpMethod.Delete, $"{Addresses}/{second.Id}", login.AccessToken);

        var remaining = await Db.Addresses.AsNoTracking().SingleAsync();
        remaining.Id.Should().Be(first.Id);
        remaining.IsDefault.Should().BeTrue();
    }

    [Fact]
    public async Task OtherUsersAddress_IsNotFoundForUpdateDeleteAndSetDefault()
    {
        var an = await SignUpAndLoginAsync("an@example.com");
        var binh = await SignUpAndLoginAsync("binh@example.com");
        var anAddress = await CreateAddressAsync(an.AccessToken);

        (await SendAsync(HttpMethod.Put, $"{Addresses}/{anAddress.Id}", binh.AccessToken, NewAddress("Hack")))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Put, $"{Addresses}/{anAddress.Id}/default", binh.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Delete, $"{Addresses}/{anAddress.Id}", binh.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ListAddressesAsync(binh.AccessToken)).Should().BeEmpty();
        (await Db.Addresses.AsNoTracking().SingleAsync()).AddressLine.Should().Be("1 Xuân Thủy");
    }

    [Fact]
    public async Task UnknownAddressId_Returns404()
    {
        var login = await SignUpAndLoginAsync("an@example.com");

        (await SendAsync(HttpMethod.Delete, $"{Addresses}/{Guid.NewGuid()}", login.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task EachUserHasOwnDefault()
    {
        var an = await SignUpAndLoginAsync("an@example.com");
        var binh = await SignUpAndLoginAsync("binh@example.com");

        await CreateAddressAsync(an.AccessToken);
        await CreateAddressAsync(binh.AccessToken);

        (await Db.Addresses.AsNoTracking().CountAsync(a => a.IsDefault)).Should().Be(2);
    }

    [Fact]
    public async Task List_PaginatesAndPutsDefaultFirst()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        var first = await CreateAddressAsync(login.AccessToken);
        for (var i = 2; i <= 5; i++)
            await CreateLaterAsync(login.AccessToken, $"{i} Xuân Thủy");

        var response = await SendAsync(HttpMethod.Get, $"{Addresses}?page=2&pageSize=2", login.AccessToken);

        var page = (await response.Content.ReadFromJsonAsync<PagedResult<AddressResponse>>())!;
        page.TotalCount.Should().Be(5);
        page.Items.Should().HaveCount(2);
        page.Page.Should().Be(2);

        var firstPage = (await (await SendAsync(HttpMethod.Get, $"{Addresses}?page=1&pageSize=2", login.AccessToken))
            .Content.ReadFromJsonAsync<PagedResult<AddressResponse>>())!;
        firstPage.Items[0].Id.Should().Be(first.Id);
    }

    [Fact]
    public async Task List_DefaultsToPageSize20()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        await CreateAddressAsync(login.AccessToken);

        var page = (await (await SendAsync(HttpMethod.Get, Addresses, login.AccessToken))
            .Content.ReadFromJsonAsync<PagedResult<AddressResponse>>())!;

        page.Page.Should().Be(1);
        page.PageSize.Should().Be(20);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    public async Task List_OutOfBounds_Returns400(string query)
    {
        var login = await SignUpAndLoginAsync("an@example.com");

        (await SendAsync(HttpMethod.Get, $"{Addresses}?{query}", login.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ConcurrentDefaultSwitch_KeepsExactlyOneDefault()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        await CreateAddressAsync(login.AccessToken);
        var others = new List<AddressResponse>();
        for (var i = 2; i <= 7; i++)
            others.Add(await CreateLaterAsync(login.AccessToken, $"{i} Xuân Thủy"));

        var responses = await Task.WhenAll(others.Select(a =>
            SendAsync(HttpMethod.Put, $"{Addresses}/{a.Id}/default", login.AccessToken)));

        responses.Should().OnlyContain(r =>
            r.StatusCode == HttpStatusCode.NoContent || r.StatusCode == HttpStatusCode.Conflict);
        responses.Should().Contain(r => r.StatusCode == HttpStatusCode.NoContent);
        (await Db.Addresses.AsNoTracking().CountAsync(a => a.IsDefault)).Should().Be(1);
    }

    [Fact]
    public async Task ConcurrentFirstCreates_KeepAtMostOneDefault()
    {
        var login = await SignUpAndLoginAsync("an@example.com");

        var responses = await Task.WhenAll(Enumerable.Range(1, 5).Select(i =>
            SendAsync(HttpMethod.Post, Addresses, login.AccessToken, NewAddress($"{i} Xuân Thủy", isDefault: true))));

        responses.Should().OnlyContain(r =>
            r.StatusCode == HttpStatusCode.Created || r.StatusCode == HttpStatusCode.Conflict);
        (await Db.Addresses.AsNoTracking().CountAsync(a => a.IsDefault)).Should().Be(1);
    }

    [Fact]
    public async Task Create_ValidLocation_ReturnsProvinceAndWardNames()
    {
        var login = await SignUpAndLoginAsync("an@example.com");

        var response = await SendAsync(HttpMethod.Post, Addresses, login.AccessToken, NewAddress());

        var body = (await response.Content.ReadFromJsonAsync<AddressResponse>())!;
        (body.ProvinceCode, body.ProvinceName, body.WardCode, body.WardName).Should().Be(
            (TestLocations.HanoiCode, TestLocations.HanoiName, TestLocations.CauGiayWardCode, TestLocations.CauGiayWardName));
    }

    [Fact]
    public async Task Create_WardOfAnotherProvince_Returns400AndSavesNothing()
    {
        var login = await SignUpAndLoginAsync("an@example.com");

        var response = await SendAsync(HttpMethod.Post, Addresses, login.AccessToken,
            NewAddress() with { ProvinceCode = TestLocations.HanoiCode, WardCode = TestLocations.SaiGonWardCode });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Db.Addresses.AnyAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task Create_UnknownWard_Returns400()
    {
        var login = await SignUpAndLoginAsync("an@example.com");

        var response = await SendAsync(HttpMethod.Post, Addresses, login.AccessToken,
            NewAddress() with { WardCode = "999999" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Update_WardOfAnotherProvince_Returns400AndKeepsOldLocation()
    {
        var login = await SignUpAndLoginAsync("an@example.com");
        var address = await CreateAddressAsync(login.AccessToken);

        var response = await SendAsync(HttpMethod.Put, $"{Addresses}/{address.Id}", login.AccessToken,
            NewAddress() with { WardCode = TestLocations.SaiGonWardCode });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Db.Addresses.AsNoTracking().SingleAsync()).WardCode.Should().Be(TestLocations.CauGiayWardCode);
    }
}
