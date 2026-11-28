using BookStore.Application.Common.Exceptions;
using BookStore.Application.Payments;
using Microsoft.Extensions.Options;

namespace BookStore.Infrastructure.VnPay;

/// <summary>Nối cấu hình VnPay với <see cref="VnPayLibrary"/>; chưa cấu hình thì báo 503 rõ ràng thay vì ký bằng khóa rỗng.</summary>
public class VnPayService(IOptions<VnPayOptions> options) : IVnPayService
{
    public bool IsConfigured => options.Value.IsConfigured;

    public string BuildPaymentUrl(VnPayPaymentUrlRequest request)
    {
        if (!IsConfigured)
            throw new ServiceUnavailableException("Thanh toán VNPay hiện chưa được cấu hình.");
        return new VnPayLibrary(options.Value).CreatePaymentUrl(request);
    }

    public bool VerifySignature(IEnumerable<KeyValuePair<string, string?>> parameters) =>
        IsConfigured && new VnPayLibrary(options.Value).VerifySignature(parameters);
}
