using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace BookStore.IntegrationTests.Infrastructure;

public class BookStoreApiFactory(string connectionString, string environment = "Development")
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        // Test-only controller để ép API ném từng loại exception.
        builder.ConfigureServices(services =>
            services.AddControllers().AddApplicationPart(typeof(BookStoreApiFactory).Assembly));
    }
}
