namespace BookStore.Api.Extensions;

public static class CorsExtensions
{
    private const string DefaultDevOrigin = "http://localhost:3000";

    /// <summary>
    /// Cấu hình CORS theo môi trường:
    /// Development mặc định cho phép <c>http://localhost:3000</c> (hoặc <c>Cors:AllowedOrigins</c>);
    /// Production chỉ cho phép origin được cấu hình và cấm wildcard.
    /// </summary>
    public static IServiceCollection AddAppCors(
        this IServiceCollection services, IConfiguration config, IHostEnvironment environment)
    {
        var origins = config.GetStringList("Cors:AllowedOrigins");

        if (environment.IsDevelopment())
        {
            if (origins.Length == 0)
                origins = [DefaultDevOrigin];
        }
        else if (origins.Any(o => o.Contains('*')))
        {
            throw new InvalidOperationException(
                "Cấu hình CORS không hợp lệ: không cho phép wildcard (*) ở môi trường ngoài Development.");
        }

        services.AddCors(options => options.AddDefaultPolicy(policy =>
        {
            if (origins.Length == 0)
                return;

            policy.WithOrigins(origins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials()
                // Trình duyệt chỉ đọc được các header này từ response cross-origin nếu được expose.
                .WithExposedHeaders("X-Correlation-Id", "Retry-After", "Location");
        }));

        return services;
    }
}
