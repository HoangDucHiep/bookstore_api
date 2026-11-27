using BookStore.Application.Common.Interfaces;
using BookStore.Infrastructure.Auth;
using BookStore.Infrastructure.Common;
using BookStore.Infrastructure.Email;
using BookStore.Infrastructure.HealthChecks;
using BookStore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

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
        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");
        return services;
    }
}
