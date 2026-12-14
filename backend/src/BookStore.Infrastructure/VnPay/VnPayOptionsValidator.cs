using Microsoft.Extensions.Options;

namespace BookStore.Infrastructure.VnPay;

/// <summary>
/// Chặn app khởi động khi VNPay được điền dở dang hoặc sai định dạng. Không điền gì cả thì hợp lệ (VNPay tắt),
/// để Development và test chạy được mà không cần khóa.
/// </summary>
public class VnPayOptionsValidator : IValidateOptions<VnPayOptions>
{
    // vnp_ReturnUrl và vnp_OrderType có tối đa 255/100 ký tự theo tài liệu.
    private const int ReturnUrlMaxLength = 255;

    public ValidateOptionsResult Validate(string? name, VnPayOptions options)
    {
        if (!options.IsAnyRequiredValueSet)
            return ValidateOptionsResult.Success;

        var errors = Validate(options);
        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }

    internal static List<string> Validate(VnPayOptions options)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(options.TmnCode))
            errors.Add("Thiếu VnPay:TmnCode (VnPay__TmnCode).");
        if (string.IsNullOrWhiteSpace(options.HashSecret))
            errors.Add("Thiếu VnPay:HashSecret (VnPay__HashSecret).");
        if (!IsAbsoluteHttpUrl(options.BaseUrl, allowQuery: false))
            errors.Add("VnPay:BaseUrl (VnPay__BaseUrl) phải là URL http(s) tuyệt đối và không có query string.");
        if (!IsAbsoluteHttpUrl(options.ReturnUrl, allowQuery: true) || options.ReturnUrl.Length > ReturnUrlMaxLength)
            errors.Add($"VnPay:ReturnUrl (VnPay__ReturnUrl) phải là URL http(s) tuyệt đối, tối đa {ReturnUrlMaxLength} ký tự.");
        if (options.Locale is not ("vn" or "en"))
            errors.Add("VnPay:Locale phải là \"vn\" hoặc \"en\".");
        if (string.IsNullOrWhiteSpace(options.Version) || string.IsNullOrWhiteSpace(options.OrderType))
            errors.Add("VnPay:Version và VnPay:OrderType không được để trống.");
        return errors;
    }

    private static bool IsAbsoluteHttpUrl(string value, bool allowQuery) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme is "http" or "https"
        && (allowQuery || string.IsNullOrEmpty(uri.Query));
}
