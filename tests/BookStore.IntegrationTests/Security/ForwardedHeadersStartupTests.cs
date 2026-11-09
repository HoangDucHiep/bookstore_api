using System.Net;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace BookStore.IntegrationTests.Security;

[Collection(PostgresCollection.Name)]
public class ForwardedHeadersStartupTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("Production", true)]
    [InlineData("Development", false)]
    public void NoTrustedProxies_WarnsOnceOnlyOutsideDevelopment(string environment, bool expectWarning)
    {
        var sink = new ListSink();
        using var factory = new BookStoreApiFactory(postgres.ConnectionString, environment)
            .WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<ILogEventSink>(sink)));

        using var _ = factory.CreateClient();

        var warnings = sink.Events.Where(e =>
            e.Level == LogEventLevel.Warning && e.RenderMessage().Contains("ForwardedHeaders:KnownProxies")).ToList();
        warnings.Should().HaveCount(expectWarning ? 1 : 0);
    }

    [Fact]
    public void ConfiguredProxy_DoesNotWarn()
    {
        var sink = new ListSink();
        using var factory = new BookStoreApiFactory(postgres.ConnectionString, "Production")
            .WithWebHostBuilder(b =>
            {
                b.UseSetting("ForwardedHeaders:KnownProxies:0", "10.0.0.5");
                b.ConfigureServices(s => s.AddSingleton<ILogEventSink>(sink));
            });

        using var _ = factory.CreateClient();

        sink.Events.Should().NotContain(e => e.RenderMessage().Contains("ForwardedHeaders:KnownProxies"));
    }

    [Theory]
    [InlineData("ForwardedHeaders:KnownProxies:0", "not-an-ip")]
    [InlineData("ForwardedHeaders:KnownNetworks:0", "10.0.0.0/99")]
    public void InvalidProxySetting_FailsAtStartupNamingSettingAndValue(string key, string value)
    {
        using var factory = new BookStoreApiFactory(postgres.ConnectionString, "Production")
            .WithWebHostBuilder(b => b.UseSetting(key, value));

        var act = () => factory.CreateClient();

        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{key[..key.LastIndexOf(':')]}*{value}*");
    }

    [Fact]
    public async Task Staging_HttpRequest_DoesNotRedirectOrSendHsts()
    {
        await using var factory = new BookStoreApiFactory(postgres.ConnectionString, "Staging")
            .WithWebHostBuilder(b => b.UseSetting("HTTPS_PORT", "443"));
        using var client = factory.CreateClient(new() { AllowAutoRedirect = false });

        var response = await client.GetAsync("http://api.example.com/api/v1/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.Contains("Strict-Transport-Security").Should().BeFalse();
    }

    private sealed class ListSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];

        public void Emit(LogEvent logEvent)
        {
            lock (Events)
                Events.Add(logEvent);
        }
    }
}
