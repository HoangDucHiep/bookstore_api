using BookStore.Infrastructure.Storage;
using FluentAssertions;
using Microsoft.Extensions.Options;

namespace BookStore.UnitTests.Images;

public class R2OptionsTests
{
    private const string TestAccessKeyId = "AKIA-TEST-ACCESS-KEY-ID";
    private const string TestSecretAccessKey = "super-secret-r2-key-value-12345";

    private static R2Options ValidOptions() => new()
    {
        AccountId = "acc1234567890",
        AccessKeyId = TestAccessKeyId,
        SecretAccessKey = TestSecretAccessKey,
        BucketName = "bookstore-images",
        PublicBaseUrl = "https://cdn.example.com",
    };

    [Fact]
    public void ToString_RedactsAccessKeyIdAndSecretAccessKey()
    {
        var options = ValidOptions();

        var text = options.ToString();

        text.Should().NotContain(TestAccessKeyId);
        text.Should().NotContain(TestSecretAccessKey);
        text.Should().Contain("acc1234567890");
        text.Should().Contain("bookstore-images");
    }

    [Fact]
    public void Validate_WhenAllOptionsValid_Succeeds()
    {
        var validator = new R2OptionsValidator();

        var result = validator.Validate(Options.DefaultName, ValidOptions());

        result.Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("AccountId")]
    [InlineData("AccessKeyId")]
    [InlineData("SecretAccessKey")]
    [InlineData("BucketName")]
    [InlineData("PublicBaseUrl")]
    public void Validate_WhenRequiredOptionMissing_FailsWithoutLeakingSecrets(string missingField)
    {
        var options = ValidOptions();
        switch (missingField)
        {
            case "AccountId": options.AccountId = ""; break;
            case "AccessKeyId": options.AccessKeyId = "   "; break;
            case "SecretAccessKey": options.SecretAccessKey = ""; break;
            case "BucketName": options.BucketName = ""; break;
            case "PublicBaseUrl": options.PublicBaseUrl = ""; break;
        }
        var validator = new R2OptionsValidator();

        var result = validator.Validate(Options.DefaultName, options);

        result.Failed.Should().BeTrue();
        result.FailureMessage.Should().Contain($"R2:{missingField}");
        result.FailureMessage.Should().NotContain(TestAccessKeyId);
        result.FailureMessage.Should().NotContain(TestSecretAccessKey);
    }

    [Theory]
    [InlineData("/relative/path")]
    [InlineData("ftp://cdn.example.com")]
    [InlineData("not a url")]
    public void Validate_WhenPublicBaseUrlInvalid_Fails(string badUrl)
    {
        var options = ValidOptions();
        options.PublicBaseUrl = badUrl;
        var validator = new R2OptionsValidator();

        var result = validator.Validate(Options.DefaultName, options);

        result.Failed.Should().BeTrue();
        result.FailureMessage.Should().Contain("R2:PublicBaseUrl");
    }

    [Theory]
    [InlineData("acc/evil")]
    [InlineData("user@evil.com")]
    [InlineData("acc with space")]
    public void Validate_WhenAccountIdInvalid_Fails(string badAccountId)
    {
        var options = ValidOptions();
        options.AccountId = badAccountId;
        var validator = new R2OptionsValidator();

        var result = validator.Validate(Options.DefaultName, options);

        result.Failed.Should().BeTrue();
        result.FailureMessage.Should().Contain("R2:AccountId");
    }
}
