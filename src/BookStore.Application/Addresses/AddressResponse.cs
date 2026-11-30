namespace BookStore.Application.Addresses;

public record AddressResponse(
    Guid Id, string ReceiverName, string Phone, string ProvinceCode, string ProvinceName,
    string WardCode, string WardName, string AddressLine, bool IsDefault, DateTime CreatedAt);
