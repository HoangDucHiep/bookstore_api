using BookStore.Application.Common.Interfaces;
using BookStore.Infrastructure;
using BookStore.Infrastructure.Email;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BookStore.UnitTests.Email;

public class EmailProviderSelectionTests
{
    private const string ApiKey = "re_selection_secret_456";

    private static ServiceProvider Build(Dictionary<string, string?> settings)
    {
        settings["ConnectionStrings:Default"] = "Host=localhost;Database=x";
        var config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(config);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void AddInfrastructure_WithoutProvider_UsesSmtp()
    {
        using var sp = Build([]);

        sp.GetRequiredService<IEmailSender>().Should().BeOfType<SmtpEmailSender>();
    }

    [Fact]
    public void AddInfrastructure_WithResendProvider_UsesResend()
    {
        using var sp = Build(new()
        {
            ["Email:Provider"] = "Resend",
            ["Email:From"] = "noreply@example.com",
            ["Resend:ApiKey"] = ApiKey,
        });

        sp.GetRequiredService<IEmailSender>().Should().BeOfType<ResendEmailSender>();
    }

    [Fact]
    public void AddInfrastructure_WithUnknownProvider_Throws()
    {
        var act = () => Build(new() { ["Email:Provider"] = "Pigeon" });

        act.Should().Throw<InvalidOperationException>().WithMessage("*Email:Provider*");
    }

    [Theory]
    [InlineData("Resend:ApiKey")]
    [InlineData("Email:From")]
    public void ResendOptions_WhenRequiredSettingMissing_FailsNamingSettingWithoutValues(string missingKey)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Email:Provider"] = "Resend",
            ["Email:From"] = "noreply@example.com",
            ["Resend:ApiKey"] = ApiKey,
            [missingKey] = "",
        };
        using var sp = Build(settings);

        var act = () => sp.GetRequiredService<IOptions<ResendOptions>>().Value;

        var ex = act.Should().Throw<OptionsValidationException>().Which;
        ex.Message.Should().Contain(missingKey);
        ex.ToString().Should().NotContain(ApiKey).And.NotContain("noreply@example.com");
    }
}
