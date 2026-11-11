using BookStore.Application.Stats;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Stats;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/admin/stats")]
public class AdminStatsController(IAdminStatsService statsService) : ControllerBase
{
    /// <summary>Tổng quan: doanh thu, số đơn theo trạng thái, số khách hàng và danh sách sách sắp hết hàng (ngưỡng mặc định 5).</summary>
    [HttpGet("overview")]
    [ProducesResponseType<AdminStatsOverviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetOverviewAsync([FromQuery] AdminStatsOverviewQuery query, CancellationToken cancellationToken) =>
        Ok(await statsService.GetOverviewAsync(query, cancellationToken));

    /// <summary>Doanh thu theo ngày hoặc tháng (giờ Việt Nam, theo PaidAt) cho khoảng from..to (gồm cả hai ngày, tối đa 366 ngày); bucket trống trả 0.</summary>
    [HttpGet("revenue")]
    [ProducesResponseType<RevenueStatsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetRevenueAsync([FromQuery] RevenueStatsQuery query, CancellationToken cancellationToken) =>
        Ok(await statsService.GetRevenueAsync(query, cancellationToken));

    /// <summary>Top sách bán chạy theo SoldCount (tăng khi đơn Completed), giới hạn 1..50, mặc định 10.</summary>
    [HttpGet("top-books")]
    [ProducesResponseType<IReadOnlyList<TopBookResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetTopBooksAsync([FromQuery] TopBooksQuery query, CancellationToken cancellationToken) =>
        Ok(await statsService.GetTopBooksAsync(query, cancellationToken));
}
