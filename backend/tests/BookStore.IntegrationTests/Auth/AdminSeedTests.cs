using System.Net;
using BookStore.Domain.Users;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Auth;

[Collection(PostgresCollection.Name)]
public class AdminSeedTests(PostgresFixture postgres) : AuthApiTestBase(postgres)
{
    private const string AdminPassword = "AdminPass123";

    protected override IReadOnlyDictionary<string, string> ExtraSettings => new Dictionary<string, string>
    {
        ["Admin:Email"] = " Admin@Example.com ",
        ["Admin:Password"] = AdminPassword,
    };

    [Fact]
    public async Task SeededAdmin_CanLoginAndPassAdminOnlyEndpoint()
    {
        var login = await ReadAuthAsync(await LoginAsync("admin@example.com", AdminPassword));

        (await GetAsAsync("/test/auth/admin-only", login.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Db.Users.AsNoTracking().SingleAsync()).Role.Should().Be(UserRole.Admin);
    }

    [Fact]
    public async Task SeededAdmin_PasswordIsStoredHashed()
    {
        var admin = await Db.Users.AsNoTracking().SingleAsync();

        admin.PasswordHash.Should().NotContain(AdminPassword);
    }
}
