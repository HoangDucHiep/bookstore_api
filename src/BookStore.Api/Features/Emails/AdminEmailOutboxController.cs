using BookStore.Application.Common.Models;
using BookStore.Application.Emails;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Emails;

/// <summary>Admin theo dõi email outbox (MAIL-4).</summary>
[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/admin/email-outbox")]
public class AdminEmailOutboxController(IAdminEmailOutboxService outboxService) : ControllerBase
{
    /// <summary>Danh sách email trong outbox (phân trang, mới nhất trước), lọc status = Pending/Sent/Failed; không trả nội dung email.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<AdminEmailOutboxItemResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListAsync([FromQuery] AdminEmailOutboxQuery query, CancellationToken cancellationToken) =>
        Ok(await outboxService.ListAsync(query, cancellationToken));
}
