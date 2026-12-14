namespace BookStore.Application.Payments;

public interface IVnPayReturnService
{
    /// <summary>Verify chữ ký ReturnUrl và dựng kết quả hiển thị. Không đọc, không ghi DB: chỉ IPN được đổi trạng thái.</summary>
    VnPayReturnResponse Handle(IReadOnlyList<KeyValuePair<string, string?>> query);
}
