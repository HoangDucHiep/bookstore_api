using BookStore.Domain.Common;
using BookStore.Domain.Locations;

namespace BookStore.Domain.Users;

/// <summary>Địa chỉ giao hàng của một user. Mỗi user có tối đa một địa chỉ mặc định.</summary>
public class Address
{
    private Address() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string ReceiverName { get; private set; } = "";
    public string Phone { get; private set; } = "";
    public string ProvinceCode { get; private set; } = "";
    public Province? Province { get; private set; }
    public string WardCode { get; private set; } = "";
    public Ward? Ward { get; private set; }
    /// <summary>Số nhà và tên đường.</summary>
    public string AddressLine { get; private set; } = "";
    public bool IsDefault { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public static Address Create(
        Guid userId, string receiverName, string phone, string provinceCode,
        string wardCode, string addressLine, bool isDefault, DateTime now)
    {
        var address = new Address
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            IsDefault = isDefault,
            CreatedAt = now,
        };
        address.Update(receiverName, phone, provinceCode, wardCode, addressLine);
        return address;
    }

    /// <summary>Sửa thông tin giao hàng; trạng thái mặc định đổi riêng qua MakeDefault/ClearDefault.</summary>
    public void Update(string receiverName, string phone, string provinceCode, string wardCode, string addressLine)
    {
        if (string.IsNullOrWhiteSpace(receiverName)
            || string.IsNullOrWhiteSpace(phone)
            || string.IsNullOrWhiteSpace(provinceCode)
            || string.IsNullOrWhiteSpace(wardCode)
            || string.IsNullOrWhiteSpace(addressLine))
            throw new DomainException("Địa chỉ phải có đủ người nhận, số điện thoại, tỉnh/thành, phường/xã và số nhà, tên đường.");

        ReceiverName = receiverName.Trim();
        Phone = phone.Trim();
        ProvinceCode = provinceCode.Trim();
        WardCode = wardCode.Trim();
        AddressLine = addressLine.Trim();
    }

    public void MakeDefault() => IsDefault = true;

    public void ClearDefault() => IsDefault = false;
}
