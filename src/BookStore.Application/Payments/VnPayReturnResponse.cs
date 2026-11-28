namespace BookStore.Application.Payments;

/// <summary>
/// Kết quả hiển thị cho khách sau khi quay về từ VNPay. Chỉ phản ánh dữ liệu trên URL (đã verify chữ ký);
/// trạng thái đơn cuối cùng do IPN quyết định nên client nên đọc lại đơn qua <c>GET /api/v1/orders/{id}</c>.
/// </summary>
public sealed record VnPayReturnResponse(
    bool SignatureValid,
    bool Success,
    string? TxnRef,
    decimal? Amount,
    string? ResponseCode,
    string Message);
