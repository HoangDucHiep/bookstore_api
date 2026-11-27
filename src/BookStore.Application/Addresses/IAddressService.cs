using BookStore.Application.Common.Models;

namespace BookStore.Application.Addresses;

/// <summary>Địa chỉ của user đang đăng nhập; địa chỉ của người khác luôn như không tồn tại (NotFoundException).</summary>
public interface IAddressService
{
    Task<PagedResult<AddressResponse>> ListAsync(AddressListQuery query, CancellationToken cancellationToken);

    /// <summary>Xem một địa chỉ của chính mình; ném NotFoundException nếu không tồn tại hoặc của người khác.</summary>
    Task<AddressResponse> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Địa chỉ đầu tiên tự thành mặc định. Ném ConflictException nếu đụng độ khi đổi mặc định song song.</summary>
    Task<AddressResponse> CreateAsync(AddressRequest request, CancellationToken cancellationToken);

    Task<AddressResponse> UpdateAsync(Guid id, AddressRequest request, CancellationToken cancellationToken);

    /// <summary>Xóa địa chỉ; nếu là mặc định thì địa chỉ tạo gần nhất còn lại được nâng lên mặc định.</summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);

    Task SetDefaultAsync(Guid id, CancellationToken cancellationToken);
}
