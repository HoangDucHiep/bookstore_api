using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using BookStore.Infrastructure.Persistence.Seed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BookStore.IntegrationTests.Infrastructure;

public class BookStoreApiFactory(string connectionString, string environment = "Development")
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        // Secret chỉ dành cho test (không phải secret thật); cấu hình thật luôn đến từ User Secrets/biến môi trường.
        builder.UseSetting("Jwt:Issuer", "bookstore-tests");
        builder.UseSetting("Jwt:Audience", "bookstore-tests");
        builder.UseSetting("Jwt:Secret", "test-only-secret-key-at-least-32-characters-long");
        builder.UseSetting("RateLimiting:GlobalPermitLimit", "10000");
        // Test-only controller để ép API ném từng loại exception.
        builder.ConfigureServices(services =>
        {
            services.AddControllers().AddApplicationPart(typeof(BookStoreApiFactory).Assembly);

            // Database test lấy từ template đã seed sẵn, và nhiều test chạy app trên database chưa migrate
            // (seeder sẽ lỗi vì chưa có bảng) nên bỏ seeder đơn vị hành chính khỏi host.
            foreach (var d in services.Where(d => d.ServiceType == typeof(IHostedService)
                                                  && d.ImplementationType == typeof(AdministrativeUnitSeedHostedService)).ToList())
                services.Remove(d);
        });
    }
}
