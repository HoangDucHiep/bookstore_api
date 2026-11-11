using System.Linq.Expressions;
using BookStore.Domain.Orders;

namespace BookStore.Application.Stats;

/// <summary>
/// Điểm DUY NHẤT định nghĩa Revenue (GLOSSARY, PRD 6.9, ADR 0001): đơn đã trả tiền (<c>Paid</c>, nên đã loại <c>Refunded</c>)
/// và không phải <c>Expired</c> (Late Payment: IPN đến sau khi đơn hết hạn vẫn đặt Paid nhưng giữ Expired).
/// Mọi thống kê doanh thu phải lọc qua <see cref="Qualifies"/>; muốn đổi định nghĩa chỉ sửa ở đây.
/// </summary>
public static class RevenueRules
{
    public static readonly Expression<Func<Order, bool>> Qualifies =
        o => o.PaymentStatus == PaymentStatus.Paid && o.Status != OrderStatus.Expired && o.PaidAt != null;

    public static IQueryable<Order> WhereRevenue(this IQueryable<Order> orders) => orders.Where(Qualifies);
}
