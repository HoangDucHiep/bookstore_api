using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Orders;

internal static class OrderLocking
{
    /// <summary>
    /// Khóa dòng Order (SELECT ... FOR UPDATE) tới hết transaction hiện tại để hủy và chuyển trạng thái song song
    /// trên cùng đơn chạy tuần tự; người đến sau đọc lại trạng thái đã commit. Khi có <paramref name="ownerId"/>,
    /// đơn của người khác cũng là NotFound. Phải gọi trong transaction và trước mọi khóa sách/coupon.
    /// QUY TẮC: mọi nơi GHI một Order (admin chuyển trạng thái, hủy, và sau này là IPN VNPay và job hết hạn)
    /// đều phải gọi hàm này trước tiên; bỏ qua nó là mở đường cho chuyển trạng thái chồng chéo và trả kho/coupon hai lần.
    /// </summary>
    public static async Task<Order> LockOrderForUpdateAsync(
        this IAppDbContext db, Guid orderId, Guid? ownerId, CancellationToken cancellationToken)
    {
        var order = ownerId is { } owner
            ? await db.Orders
                .FromSqlInterpolated($"""SELECT * FROM "Orders" WHERE "Id" = {orderId} AND "UserId" = {owner} FOR UPDATE""")
                .SingleOrDefaultAsync(cancellationToken)
            : await db.Orders
                .FromSqlInterpolated($"""SELECT * FROM "Orders" WHERE "Id" = {orderId} FOR UPDATE""")
                .SingleOrDefaultAsync(cancellationToken);
        if (order is null)
            throw new NotFoundException("Không tìm thấy đơn hàng.");

        // Nạp dòng hàng vào đơn đã theo dõi (EF tự gắn vào Order.Items); việc trả kho/tăng SoldCount tự sắp theo BookId tăng dần.
        await db.OrderItems.Where(i => i.OrderId == orderId).LoadAsync(cancellationToken);
        return order;
    }
}
