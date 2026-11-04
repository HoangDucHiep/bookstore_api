namespace BookStore.Application.Profile;

public interface IProfileService
{
    Task<ProfileResponse> GetAsync(CancellationToken cancellationToken);

    /// <summary>Chỉ sửa họ tên và số điện thoại của chính user đang đăng nhập.</summary>
    Task<ProfileResponse> UpdateAsync(UpdateProfileRequest request, CancellationToken cancellationToken);
}
