using System.Net.Http.Json;
using BookStore.Application.Addresses;
using BookStore.IntegrationTests.Auth;
using BookStore.IntegrationTests.Infrastructure;

namespace BookStore.IntegrationTests.Profile;

public abstract class ProfileAndAddressTestBase(PostgresFixture postgres) : AuthApiTestBase(postgres)
{
    protected const string Addresses = "/api/v1/me/addresses";

    protected static AddressRequest NewAddress(string street = "1 Xuân Thủy", bool isDefault = false) =>
        new("Nguyễn An", "0901234567", TestLocations.HanoiCode, TestLocations.CauGiayWardCode, street, isDefault);

    protected Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string accessToken, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new("Bearer", accessToken);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return Client.SendAsync(request);
    }

    protected async Task<AddressResponse> CreateAddressAsync(string token, string street = "1 Xuân Thủy", bool isDefault = false)
    {
        var response = await SendAsync(HttpMethod.Post, Addresses, token, NewAddress(street, isDefault));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AddressResponse>())!;
    }

    protected async Task<IReadOnlyList<AddressResponse>> ListAddressesAsync(string token)
    {
        var response = await SendAsync(HttpMethod.Get, $"{Addresses}?pageSize=100", token);
        response.EnsureSuccessStatusCode();
        var page = await response.Content.ReadFromJsonAsync<BookStore.Application.Common.Models.PagedResult<AddressResponse>>();
        return page!.Items;
    }

    /// <summary>Tạo các địa chỉ cách nhau một khoảng thời gian để thứ tự "mới nhất" xác định.</summary>
    protected async Task<AddressResponse> CreateLaterAsync(string token, string street, bool isDefault = false)
    {
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
        return await CreateAddressAsync(token, street, isDefault);
    }
}
