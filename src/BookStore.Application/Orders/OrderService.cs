using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Orders;

public class OrderService(IAppDbContext db, ICurrentUser currentUser) : IOrderService
{
    public async Task<OrderResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Chưa đăng nhập.");

        // Lọc theo UserId ngay trong truy vấn: đơn của người khác không bao giờ được nạp, và trả 404 như đơn không tồn tại.
        var order = await db.Orders.AsNoTracking().Include(o => o.Items)
            .SingleOrDefaultAsync(o => o.Id == id && o.UserId == userId, cancellationToken);

        return order is null ? throw new NotFoundException("Không tìm thấy đơn hàng.") : OrderResponse.From(order);
    }
}
