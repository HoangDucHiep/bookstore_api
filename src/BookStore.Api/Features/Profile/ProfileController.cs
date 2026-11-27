using BookStore.Application.Profile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Profile;

[ApiController]
[Authorize]
[Route("api/v1/me")]
public class ProfileController(IProfileService profileService) : ControllerBase
{
    /// <summary>Xem hồ sơ của user đang đăng nhập.</summary>
    [HttpGet]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAsync(CancellationToken cancellationToken) =>
        Ok(await profileService.GetAsync(cancellationToken));

    /// <summary>Sửa họ tên và số điện thoại (email và role không sửa được).</summary>
    [HttpPut]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateAsync(UpdateProfileRequest request, CancellationToken cancellationToken) =>
        Ok(await profileService.UpdateAsync(request, cancellationToken));
}
