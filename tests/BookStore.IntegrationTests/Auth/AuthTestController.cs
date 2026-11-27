using BookStore.Application.Common.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.IntegrationTests.Auth;

/// <summary>Endpoint chỉ dành cho test để kiểm tra phân quyền và ICurrentUser.</summary>
[ApiController]
[Route("test/auth")]
public class AuthTestController(ICurrentUser currentUser) : ControllerBase
{
    [HttpGet("admin-only")]
    [Authorize(Roles = "Admin")]
    public IActionResult AdminOnly() => Ok(new { currentUser.UserId, currentUser.IsAdmin });

    [HttpGet("any-user")]
    [Authorize]
    public IActionResult AnyUser() => Ok(new { currentUser.UserId, currentUser.IsAdmin });
}
