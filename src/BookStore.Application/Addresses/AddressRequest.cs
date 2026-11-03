namespace BookStore.Application.Addresses;

/// <summary>Dùng cho cả tạo và sửa. IsDefault=true chuyển mặc định sang địa chỉ này; false không bỏ mặc định hiện có.</summary>
public record AddressRequest(
    string ReceiverName, string Phone, string Province, string District, string Ward, string Street, bool IsDefault);
