using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Common.Models;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Orders;

public class OrderService(IAppDbContext db, ICurrentUser currentUser) : IOrderService
{
    public async Task<PagedResult<OrderListItemResponse>> ListAsync(
        OrderListQuery query, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var orders = db.Orders.AsNoTracking().Where(o => o.UserId == userId);

        if (query.Status is { } status)
            orders = orders.Where(o => o.Status == status);

        var total = await orders.CountAsync(cancellationToken);
        var items = await orders
            .OrderByDescending(o => o.CreatedAt)
            .ThenBy(o => o.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(o => new OrderListItemResponse(
                o.Id,
                o.OrderNumber,
                o.Status,
                o.PaymentStatus,
                o.Total,
                o.Items.Count,
                o.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<OrderListItemResponse>(items, query.Page, query.PageSize, total);
    }

    public async Task<OrderResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        // Lọc theo UserId ngay trong truy vấn: đơn của người khác không bao giờ được nạp, và trả 404 như đơn không tồn tại.
        var order = await db.Orders.AsNoTracking().Include(o => o.Items)
            .SingleOrDefaultAsync(o => o.Id == id && o.UserId == userId, cancellationToken);

        return order is null ? throw new NotFoundException("Không tìm thấy đơn hàng.") : OrderResponse.From(order);
    }

    private Guid RequireUserId() => currentUser.UserId ?? throw new UnauthorizedException("Chưa đăng nhập.");
}
