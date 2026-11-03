using BookStore.Domain.Common;

namespace BookStore.Domain.Users;

/// <summary>Địa chỉ giao hàng của một user. Mỗi user có tối đa một địa chỉ mặc định.</summary>
public class Address
{
    private Address() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string ReceiverName { get; private set; } = "";
    public string Phone { get; private set; } = "";
    public string Province { get; private set; } = "";
    public string District { get; private set; } = "";
    public string Ward { get; private set; } = "";
    public string Street { get; private set; } = "";
    public bool IsDefault { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public static Address Create(
        Guid userId, string receiverName, string phone, string province, string district,
        string ward, string street, bool isDefault, DateTime now)
    {
        var address = new Address
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            IsDefault = isDefault,
            CreatedAt = now,
        };
        address.Update(receiverName, phone, province, district, ward, street);
        return address;
    }

    /// <summary>Sửa thông tin giao hàng; trạng thái mặc định đổi riêng qua MakeDefault/ClearDefault.</summary>
    public void Update(string receiverName, string phone, string province, string district, string ward, string street)
    {
        if (string.IsNullOrWhiteSpace(receiverName)
            || string.IsNullOrWhiteSpace(phone)
            || string.IsNullOrWhiteSpace(province)
            || string.IsNullOrWhiteSpace(district)
            || string.IsNullOrWhiteSpace(ward)
            || string.IsNullOrWhiteSpace(street))
            throw new DomainException("Địa chỉ phải có đủ người nhận, số điện thoại, tỉnh, quận/huyện, phường/xã và đường.");

        ReceiverName = receiverName.Trim();
        Phone = phone.Trim();
        Province = province.Trim();
        District = district.Trim();
        Ward = ward.Trim();
        Street = street.Trim();
    }

    public void MakeDefault() => IsDefault = true;

    public void ClearDefault() => IsDefault = false;
}
