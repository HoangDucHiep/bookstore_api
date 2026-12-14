using BookStore.Application.Profile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Profile;

[ApiController]
[Authorize]
[Route("api/v1/me")]
public class ProfileController(IProfileService profileService) : ControllerBase
{
    // Chặn body quá lớn từ sớm (5 MB cho ảnh + dư cho phần multipart); giới hạn 5 MB chính xác nằm ở service.
    private const long MaxRequestBytes = 6 * 1024 * 1024;

    /// <summary>Xem hồ sơ của user đang đăng nhập.</summary>
    [HttpGet]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAsync(CancellationToken cancellationToken) =>
        Ok(await profileService.GetAsync(cancellationToken));

    /// <summary>Sửa họ tên và số điện thoại (email và role không sửa được).</summary>
    [HttpPut]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateAsync(UpdateProfileRequest request, CancellationToken cancellationToken) =>
        Ok(await profileService.UpdateAsync(request, cancellationToken));

    /// <summary>Tải lên hoặc thay ảnh đại diện (jpg/png/webp, tối đa 5 MB).</summary>
    [HttpPost("avatar")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    public async Task<IActionResult> UploadAvatarAsync(IFormFile file, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await profileService.UploadAvatarAsync(stream, cancellationToken));
    }

    /// <summary>Xóa ảnh đại diện hiện tại của user đang đăng nhập.</summary>
    [HttpDelete("avatar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAvatarAsync(CancellationToken cancellationToken)
    {
        await profileService.DeleteAvatarAsync(cancellationToken);
        return NoContent();
    }
}
