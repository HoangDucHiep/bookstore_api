namespace BookStore.Application.Payments;

public interface IVnPayIpnService
{
    /// <summary>
    /// Xử lý một IPN VNPay: verify chữ ký → tìm giao dịch theo vnp_TxnRef → so số tiền → idempotent → cập nhật trong một transaction.
    /// Không ném lỗi nghiệp vụ ra ngoài: mọi tình huống đều quy về một <see cref="VnPayIpnResult"/> đúng bộ mã của VNPay.
    /// </summary>
    Task<VnPayIpnResult> HandleAsync(IReadOnlyList<KeyValuePair<string, string?>> query, CancellationToken cancellationToken);
}
