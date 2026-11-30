using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Locations;
using BookStore.IntegrationTests.Auth;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;

namespace BookStore.IntegrationTests.Locations;

[Collection(PostgresCollection.Name)]
public class LocationTests(PostgresFixture postgres) : AuthApiTestBase(postgres)
{
    private const string ProvincesUrl = "/api/v1/provinces";

    [Fact]
    public async Task ListProvinces_Anonymous_Returns34Provinces()
    {
        var response = await Client.GetAsync(ProvincesUrl);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var provinces = (await response.Content.ReadFromJsonAsync<List<LocationResponse>>())!;
        provinces.Should().HaveCount(34);
        provinces.Should().Contain(new LocationResponse(TestLocations.HanoiCode, TestLocations.HanoiName));
    }

    [Fact]
    public async Task ListWards_KnownProvince_ReturnsOnlyItsWards()
    {
        var response = await Client.GetAsync($"{ProvincesUrl}/{TestLocations.HanoiCode}/wards");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var wards = (await response.Content.ReadFromJsonAsync<List<LocationResponse>>())!;
        wards.Should().HaveCount(126);
        wards.Should().Contain(new LocationResponse(TestLocations.CauGiayWardCode, TestLocations.CauGiayWardName));
        wards.Should().NotContain(w => w.Code == TestLocations.SaiGonWardCode);
    }

    [Fact]
    public async Task ListWards_UnknownProvince_Returns404()
    {
        var response = await Client.GetAsync($"{ProvincesUrl}/9999/wards");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
