using Microsoft.Extensions.Options;

namespace BookStore.Infrastructure.Email;

/// <summary>Chặn app khởi động khi chọn Email:Provider=Resend nhưng thiếu cấu hình. Chỉ nêu tên cấu hình, không in giá trị.</summary>
public class ResendOptionsValidator(IOptions<EmailOptions> email) : IValidateOptions<ResendOptions>
{
    public ValidateOptionsResult Validate(string? name, ResendOptions options)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(options.ApiKey))
            errors.Add("Thiếu Resend:ApiKey (Resend__ApiKey).");
        if (string.IsNullOrWhiteSpace(email.Value.From))
            errors.Add("Thiếu Email:From (Email__From).");
        if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            errors.Add("Sai định dạng Resend:BaseUrl (Resend__BaseUrl, phải là URL http/https tuyệt đối).");
        if (options.TimeoutSeconds <= 0)
            errors.Add("Resend:TimeoutSeconds (Resend__TimeoutSeconds) phải lớn hơn 0.");

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
