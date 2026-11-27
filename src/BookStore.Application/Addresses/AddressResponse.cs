namespace BookStore.Application.Addresses;

public record AddressResponse(
    Guid Id, string ReceiverName, string Phone, string Province, string District, string Ward, string Street,
    bool IsDefault, DateTime CreatedAt);
