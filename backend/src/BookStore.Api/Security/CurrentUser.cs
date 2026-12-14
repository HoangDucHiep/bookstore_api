using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Users;
using BookStore.Infrastructure.Auth;
using Microsoft.IdentityModel.JsonWebTokens;

namespace BookStore.Api.Security;

/// <summary>Đọc user từ claim của access token trong request hiện tại.</summary>
public class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private System.Security.Claims.ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid? UserId =>
        Guid.TryParse(Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id) ? id : null;

    public bool IsAdmin => Principal?.IsInRole(UserRole.Admin.ToString()) == true;
}
