using BookStore.Application.Catalog;
using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Common.Models;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Orders;

public class AdminOrderService(IAppDbContext db) : IAdminOrderService
{
    public Task<PagedResult<AdminOrderListItemResponse>> ListAsync(AdminOrderListQuery query, CancellationToken cancellationToken)
    {
        var orders = db.Orders.AsNoTracking();

        if (query.Status is { } status)
            orders = orders.Where(o => o.Status == status);

        if (query.PaymentStatus is { } paymentStatus)
            orders = orders.Where(o => o.PaymentStatus == paymentStatus);

        if (!string.IsNullOrWhiteSpace(query.OrderNumber))
        {
            var orderNumber = query.OrderNumber.Trim().ToUpperInvariant();
            orders = orders.Where(o => o.OrderNumber.ToUpper() == orderNumber);
        }

        var projected =
            from o in orders
            join u in db.Users.AsNoTracking() on o.UserId equals u.Id
            orderby o.CreatedAt descending, o.Id
            select new AdminOrderListItemResponse(
                o.Id,
                o.OrderNumber,
                o.Status,
                o.PaymentMethod,
                o.PaymentStatus,
                o.Total,
                u.Email,
                u.FullName,
                o.CreatedAt);

        return projected.ToPagedResultAsync(query.Page, query.PageSize, cancellationToken);
    }

    public async Task<AdminOrderDetailResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var order = await (
            from o in db.Orders.AsNoTracking()
            join u in db.Users.AsNoTracking() on o.UserId equals u.Id
            where o.Id == id
            select new AdminOrderDetailResponse(
                o.Id,
                o.OrderNumber,
                o.Status,
                o.PaymentMethod,
                o.PaymentStatus,
                o.Subtotal,
                o.DiscountAmount,
                o.ShippingFee,
                o.Total,
                o.CouponCode,
                new AdminOrderCustomerResponse(u.Id, u.Email, u.FullName, u.Phone),
                new OrderAddressResponse(o.ReceiverName, o.ReceiverPhone, o.Province, o.District, o.Ward, o.Street),
                o.Note,
                o.ExpiresAt,
                o.PaidAt,
                o.CancelledAt,
                o.CancelReason,
                o.Items
                    .OrderBy(i => i.Id)
                    .Select(i => new OrderItemResponse(i.BookId, i.BookTitleSnapshot, i.UnitPrice, i.Quantity, i.LineTotal))
                    .ToList(),
                o.CreatedAt,
                o.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken);

        return order ?? throw new NotFoundException("Không tìm thấy đơn hàng.");
    }
}
