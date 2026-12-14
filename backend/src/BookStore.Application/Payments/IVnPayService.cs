namespace BookStore.Application.Payments;

/// <summary>Cổng tới VNPay cho tầng nghiệp vụ; Infrastructure cài đặt bằng VnPayLibrary + VnPayOptions.</summary>
public interface IVnPayService
{
    /// <summary>False khi thiếu cấu hình VNPay (TmnCode/HashSecret/BaseUrl/ReturnUrl); app vẫn chạy nhưng không thanh toán VNPay được.</summary>
    bool IsConfigured { get; }

    /// <summary>Dựng URL có chữ ký. Ném <see cref="Common.Exceptions.ServiceUnavailableException"/> nếu chưa cấu hình.</summary>
    string BuildPaymentUrl(VnPayPaymentUrlRequest request);

    /// <summary>Verify chữ ký của dữ liệu VNPay gửi về (IPN/ReturnUrl). False nếu thiếu/sai chữ ký hoặc VNPay chưa cấu hình.</summary>
    bool VerifySignature(IEnumerable<KeyValuePair<string, string?>> parameters);
}
