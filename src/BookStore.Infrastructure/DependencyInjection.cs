using Amazon.Runtime;
using Amazon.S3;
using BookStore.Application.Auth;
using BookStore.Application.Catalog;
using BookStore.Application.Payments;
using BookStore.Application.Common.Interfaces;
using BookStore.Infrastructure.Auth;
using BookStore.Infrastructure.Caching;
using BookStore.Infrastructure.Common;
using BookStore.Infrastructure.Email;
using BookStore.Infrastructure.HealthChecks;
using BookStore.Infrastructure.Persistence;
using BookStore.Infrastructure.Storage;
using BookStore.Infrastructure.VnPay;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BookStore.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var connectionString = config.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Thiếu ConnectionStrings:Default.");

        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connectionString));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();
        services.AddSingleton<IClock, SystemClock>();
        services.Configure<EmailOptions>(config.GetSection(EmailOptions.SectionName));
        services.Configure<SmtpOptions>(config.GetSection(SmtpOptions.SectionName));
        services.AddSingleton<EmailTemplateRenderer>();
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddScoped<IEmailOutbox, EmailOutboxService>();
        services.AddScoped<IEmailOutboxProcessor, EmailOutboxProcessor>();
        services.AddHostedService<EmailOutboxWorker>();
        services.AddOptions<JwtOptions>().Bind(config.GetSection(JwtOptions.SectionName)).ValidateOnStart();
        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.Configure<AdminOptions>(config.GetSection(AdminOptions.SectionName));
        services.AddScoped<AdminSeeder>();
        services.AddHostedService<AdminSeedHostedService>();
        services.Configure<CatalogCacheOptions>(config.GetSection(CatalogCacheOptions.SectionName));
        // MemoryCache riêng (có SizeLimit) cho catalog để không chung giới hạn với cache khác của ứng dụng.
        services.AddKeyedSingleton<IMemoryCache>(CatalogCacheOptions.SectionName, (sp, _) =>
            new MemoryCache(new MemoryCacheOptions
            {
                SizeLimit = Math.Max(1, sp.GetRequiredService<IOptions<CatalogCacheOptions>>().Value.MaxEntries),
            }));
        services.AddSingleton<ICatalogCache>(sp => new MemoryCatalogCache(
            sp.GetRequiredKeyedService<IMemoryCache>(CatalogCacheOptions.SectionName),
            sp.GetRequiredService<IOptions<CatalogCacheOptions>>()));
        services.AddOptions<VnPayOptions>().Bind(config.GetSection(VnPayOptions.SectionName)).ValidateOnStart();
        services.AddSingleton<IValidateOptions<VnPayOptions>, VnPayOptionsValidator>();
        services.AddSingleton<IVnPayService, VnPayService>();
        services.AddStorage(config);
        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");
        return services;
    }

    // Chọn IFileStorage theo Storage:Provider; provider lạ thì dừng ngay khi khởi động thay vì lỗi lúc upload.
    private static void AddStorage(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<StorageOptions>(config.GetSection(StorageOptions.SectionName));
        services.AddSingleton<IImageProcessor, ImageSharpProcessor>();

        var provider = config[$"{StorageOptions.SectionName}:Provider"] ?? StorageOptions.LocalProvider;
        if (string.Equals(provider, StorageOptions.LocalProvider, StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<LocalFileStorage>();
            services.AddSingleton<IFileStorage>(sp => sp.GetRequiredService<LocalFileStorage>());
            return;
        }

        if (string.Equals(provider, StorageOptions.R2Provider, StringComparison.OrdinalIgnoreCase))
        {
            services.AddOptions<R2Options>().Bind(config.GetSection(R2Options.SectionName)).ValidateOnStart();
            services.AddSingleton<IValidateOptions<R2Options>, R2OptionsValidator>();
            services.AddSingleton<IAmazonS3>(sp =>
            {
                var r2 = sp.GetRequiredService<IOptions<R2Options>>().Value;
                return new AmazonS3Client(
                    new BasicAWSCredentials(r2.AccessKeyId, r2.SecretAccessKey),
                    R2FileStorage.CreateClientConfig(r2));
            });
            services.AddSingleton<IFileStorage, R2FileStorage>();
            return;
        }

        throw new InvalidOperationException(
            $"Storage:Provider \"{provider}\" không được hỗ trợ (chỉ hỗ trợ \"{StorageOptions.LocalProvider}\" hoặc \"{StorageOptions.R2Provider}\").");
    }
}
