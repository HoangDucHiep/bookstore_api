namespace BookStore.Application.Profile;

public interface IProfileService
{
    Task<ProfileResponse> GetAsync(CancellationToken cancellationToken);

    /// <summary>Chỉ sửa họ tên và số điện thoại của chính user đang đăng nhập.</summary>
    Task<ProfileResponse> UpdateAsync(UpdateProfileRequest request, CancellationToken cancellationToken);

    /// <summary>Tải lên hoặc thay ảnh đại diện cho chính user đang đăng nhập.</summary>
    Task<ProfileResponse> UploadAvatarAsync(Stream content, CancellationToken cancellationToken);

    /// <summary>Xóa ảnh đại diện của chính user đang đăng nhập.</summary>
    Task DeleteAvatarAsync(CancellationToken cancellationToken);
}
