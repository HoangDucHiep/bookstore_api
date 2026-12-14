using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Common.Models;
using BookStore.Application.Emails;
using BookStore.Domain.Email;
using BookStore.IntegrationTests.Catalog;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Emails;

[Collection(PostgresCollection.Name)]
public class AdminEmailOutboxTests(PostgresFixture postgres) : CatalogApiTestBase(postgres)
{
    private const string OutboxUrl = "/api/v1/admin/email-outbox";

    private static async Task<PagedResult<AdminEmailOutboxItemResponse>> ReadPageAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PagedResult<AdminEmailOutboxItemResponse>>())!;
    }

    /// <summary>Đăng ký hai user (mỗi người một email xác nhận Pending), rồi đánh dấu email của người thứ hai là Failed.</summary>
    private async Task ArrangeOutboxAsync()
    {
        await RegisterAsync("an@example.com");
        await RegisterAsync("binh@example.com");
        var email = await Db.EmailOutbox.SingleAsync(e => e.ToEmail == "binh@example.com");
        for (var i = 0; i < EmailOutbox.MaxRetries; i++)
            email.RegisterFailure("SMTP từ chối", Clock.UtcNow);
        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();
    }

    [Fact]
    public async Task List_FiltersByStatus_AndWithoutFilterReturnsAll()
    {
        await ArrangeOutboxAsync();
        var admin = await LoginAsAdminAsync();

        var failed = await ReadPageAsync(await SendAsync(HttpMethod.Get, $"{OutboxUrl}?status=Failed", admin));
        failed.Items.Should().ContainSingle();
        failed.Items[0].ToEmail.Should().Be("binh@example.com");
        failed.Items[0].Status.Should().Be(EmailStatus.Failed);
        failed.Items[0].RetryCount.Should().Be(EmailOutbox.MaxRetries);
        failed.Items[0].LastError.Should().Be("SMTP từ chối");

        var pending = await ReadPageAsync(await SendAsync(HttpMethod.Get, $"{OutboxUrl}?status=Pending", admin));
        pending.Items.Select(e => e.ToEmail).Should().Contain("an@example.com").And.NotContain("binh@example.com");

        var all = await ReadPageAsync(await SendAsync(HttpMethod.Get, OutboxUrl, admin));
        all.TotalCount.Should().Be(await Db.EmailOutbox.CountAsync());
    }

    [Fact]
    public async Task List_NeverExposesBodyBecauseItContainsTokens()
    {
        await ArrangeOutboxAsync();
        var admin = await LoginAsAdminAsync();

        var raw = await (await SendAsync(HttpMethod.Get, OutboxUrl, admin)).Content.ReadAsStringAsync();

        raw.Should().NotContainEquivalentOf("\"body\"").And.NotContain("token=");
        raw.Should().Contain("\"status\":\"Pending\"");
    }

    [Fact]
    public async Task List_CustomerToken_Returns403_AndAnonymousReturns401()
    {
        var customer = await SignUpCustomerAsync("an@example.com");

        (await SendAsync(HttpMethod.Get, OutboxUrl, customer)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Get, OutboxUrl)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?pageSize=101")]
    [InlineData("?status=Unknown")]
    public async Task List_InvalidQuery_Returns400(string query)
    {
        var admin = await LoginAsAdminAsync();

        (await SendAsync(HttpMethod.Get, OutboxUrl + query, admin)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
