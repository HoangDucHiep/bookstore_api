using System.Globalization;
using BookStore.Application.Carts;
using BookStore.Application.Catalog;
using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Coupons;
using BookStore.Application.Payments;
using BookStore.Domain.Coupons;
using BookStore.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStore.Application.Orders;

/// <summary>
/// Checkout COD và VNPay (ORD-1..3c); VNPay tạo đơn Pending + Unpaid có hạn thanh toán, cùng transaction và cùng thao tác trừ kho/coupon như COD. Thứ tự bước cố định và chỉ lấy khóa theo một chiều
/// (Cart → Book theo BookId tăng dần → Coupon → bộ đếm mã đơn) để các checkout song song không deadlock.
/// </summary>
public class CheckoutService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IEmailOutbox emailOutbox,
    IOptions<ShippingOptions> shippingOptions,
    IOptions<OrderOptions> orderOptions,
    IVnPayService vnPay,
    ICatalogCache catalogCache,
    ILogger<CheckoutService> logger) : ICheckoutService
{
    private const string OrderPlacedTemplate = "order-placed";

    public async Task<OrderResponse> CheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Chưa đăng nhập.");

        // Chặn sớm trước khi chạm DB hay giữ khóa nào: đơn VNPay không thanh toán được thì không nên tạo (và trừ kho).
        var paymentMethod = request.PaymentMethod ?? throw new BusinessRuleException("Vui lòng chọn phương thức thanh toán.");
        if (paymentMethod == PaymentMethod.VNPay && !vnPay.IsConfigured)
            throw new ServiceUnavailableException("Thanh toán VNPay hiện chưa được cấu hình.");

        var couponCode = string.IsNullOrWhiteSpace(request.CouponCode) ? null : CouponCode.Normalize(request.CouponCode);
        var now = clock.UtcNow;

        // Địa chỉ của người khác hoặc không tồn tại đều là 404; thông tin được sao chép (snapshot) vào đơn.
        var address = await db.Addresses.AsNoTracking()
                          .Where(a => a.Id == request.AddressId && a.UserId == userId)
                          .Select(a => new ShippingAddressSnapshot(a.ReceiverName, a.Phone, a.Province, a.District, a.Ward, a.Street))
                          .SingleOrDefaultAsync(cancellationToken)
                      ?? throw new NotFoundException("Không tìm thấy địa chỉ giao hàng.");

        // Mọi lỗi/exception từ đây trở đi để transaction bị dispose mà chưa commit = rollback toàn bộ (kho, coupon, đơn, giỏ, email).
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);

        // 1. Khóa giỏ: hai checkout song song của cùng user chạy tuần tự; cái sau thấy giỏ đã rỗng.
        var cart = await db.LockForUpdateAsync(userId, cancellationToken);
        var cartItems = cart is null
            ? []
            : await db.CartItems.AsNoTracking()
                .Where(i => i.CartId == cart.Id)
                .OrderBy(i => i.BookId)
                .Select(i => new CartLine(i.BookId, i.Quantity))
                .ToListAsync(cancellationToken);
        if (cart is null || cartItems.Count == 0)
            throw new BusinessRuleException("Giỏ hàng trống, không thể đặt hàng.");

        // 2. Kiểm tra lại mọi dòng với DB hiện tại để báo đủ danh sách lỗi; bước 4 mới là chốt chặn nguyên tử.
        await EnsureAllItemsValidAsync(cartItems, cancellationToken);

        // 3-4. Trừ kho nguyên tử có điều kiện, theo BookId tăng dần; giá và tên lấy từ chính dòng vừa bị khóa/cập nhật.
        var lines = new List<OrderLine>(cartItems.Count);
        foreach (var item in cartItems)
            lines.Add(await DeductStockAsync(item, now, cancellationToken));

        var subtotal = lines.Sum(l => l.UnitPrice * l.Quantity);

        // 5. Coupon: kiểm tra lại với subtotal thật, rồi tăng UsedCount nguyên tử.
        var (coupon, discount) = couponCode is null
            ? (null, 0m)
            : await ApplyCouponAsync(couponCode, userId, subtotal, now, cancellationToken);

        var totals = OrderPricing.Calculate(subtotal, discount, shippingOptions.Value);

        // VNPay không nhận 0 đồng. Ném lỗi ở đây (trong transaction, trước khi ghi đơn) làm rollback cả việc trừ kho và tăng lượt coupon vừa làm.
        if (paymentMethod == PaymentMethod.VNPay && totals.Total <= 0)
            throw new BusinessRuleException("Đơn hàng có tổng tiền 0 đồng không thể thanh toán qua VNPay, vui lòng chọn thanh toán khi nhận hàng (COD).");

        // 6. Dựng đơn, xóa giỏ và đọc user trước; mã đơn chưa có.
        // ExpiresAt chốt một lần ở đây và không đổi khi khách thanh toán lại (PRD).
        var order = paymentMethod == PaymentMethod.VNPay
            ? Order.PlaceVnPay(
                userId, lines, totals.Discount, totals.ShippingFee,
                coupon?.Id, coupon?.Code, address, request.Note, now, now.AddMinutes(orderOptions.Value.PendingExpiryMinutes))
            : Order.PlaceCod(
                userId, lines, totals.Discount, totals.ShippingFee,
                coupon?.Id, coupon?.Code, address, request.Note, now);
        db.Orders.Add(order);

        if (coupon is not null)
            db.CouponUsages.Add(CouponUsage.Create(coupon.Id, userId, order.Id, totals.Discount, now));

        await db.CartItems.Where(i => i.CartId == cart.Id).ExecuteDeleteAsync(cancellationToken);
        cart.Touch(now);
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new UserContact(u.Email, u.FullName))
            .SingleAsync(cancellationToken);

        // 7. Bộ đếm là câu SQL cuối cùng trước SaveChanges + commit, vì khóa dòng của ngày giữ tới commit
        // và mọi checkout cùng ngày xếp hàng ở đây; phần còn lại chỉ là một lượt SaveChanges.
        order.AssignOrderNumber(await NextOrderNumberAsync(now, cancellationToken));
        EnqueueConfirmationEmail(user, order);

        await db.SaveChangesAsync(cancellationToken);
        // Không truyền token khi commit: hủy request đúng lúc này không được để lại trạng thái commit mập mờ.
        await transaction.CommitAsync(CancellationToken.None);

        InvalidateBookCache();
        return OrderResponse.From(order);
    }

    // Tồn kho đã đổi nên danh sách sách đang cache (mới nhất, bán chạy, liên quan) phải đọc lại.
    // Chỉ gọi sau commit; lỗi cache không được làm hỏng đơn đã tạo (cache tự hết hạn theo TTL).
    private void InvalidateBookCache()
    {
        try
        {
            catalogCache.Invalidate(CatalogCacheRegion.Books);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không invalidate được cache sách sau checkout.");
        }
    }

    private sealed record CartLine(Guid BookId, int Quantity);

    private async Task EnsureAllItemsValidAsync(IReadOnlyList<CartLine> cartItems, CancellationToken cancellationToken)
    {
        var bookIds = cartItems.Select(i => i.BookId).ToList();

        // Global query filter ẩn sách đã xóa; phải bỏ nó để phát hiện chứ không âm thầm bỏ sót dòng.
        var books = await db.Books.IgnoreQueryFilters().AsNoTracking()
            .Where(b => bookIds.Contains(b.Id))
            .Select(b => new { b.Id, b.Title, b.Stock, b.IsDiscontinued, b.IsDeleted })
            .ToDictionaryAsync(b => b.Id, cancellationToken);

        var invalid = new List<InvalidCheckoutItem>();
        foreach (var item in cartItems)
        {
            var book = books[item.BookId];
            var reason = CartItemInvalidReasons.For(book.IsDeleted, book.IsDiscontinued, item.Quantity, book.Stock);
            if (reason is not null)
                invalid.Add(new InvalidCheckoutItem(book.Id, book.Title, reason, item.Quantity, book.Stock));
        }

        if (invalid.Count > 0)
            throw new InvalidCheckoutItemsException(invalid);
    }

    /// <summary>
    /// Một câu UPDATE duy nhất vừa kiểm tra điều kiện (còn bán, chưa xóa, đủ hàng) vừa trừ kho; không có dòng nào bị ảnh hưởng
    /// nghĩa là hết hàng. RETURNING cho đúng tên/giá của dòng vừa bị cập nhật nên snapshot không thể lệch với lần trừ kho.
    /// </summary>
    private async Task<OrderLine> DeductStockAsync(CartLine item, DateTime now, CancellationToken cancellationToken)
    {
        var updated = await db.Database.SqlQuery<DeductedBook>($"""
            UPDATE "Books"
            SET "Stock" = "Stock" - {item.Quantity}, "UpdatedAt" = {now}
            WHERE "Id" = {item.BookId} AND NOT "IsDeleted" AND NOT "IsDiscontinued" AND "Stock" >= {item.Quantity}
            RETURNING "Title", "Price", "DiscountPrice"
            """).ToListAsync(cancellationToken);

        if (updated.Count == 0)
            throw await OutOfStockAsync(item, cancellationToken);

        var book = updated[0];
        return new OrderLine(item.BookId, book.Title, book.DiscountPrice ?? book.Price, item.Quantity);
    }

    // Đọc lại chỉ để báo lý do chính xác cho khách; transaction sẽ bị rollback ngay sau đó nên không ảnh hưởng dữ liệu.
    private async Task<InvalidCheckoutItemsException> OutOfStockAsync(CartLine item, CancellationToken cancellationToken)
    {
        var book = await db.Books.IgnoreQueryFilters().AsNoTracking()
            .Where(b => b.Id == item.BookId)
            .Select(b => new { b.Title, b.Stock, b.IsDiscontinued, b.IsDeleted })
            .SingleAsync(cancellationToken);
        var reason = CartItemInvalidReasons.For(book.IsDeleted, book.IsDiscontinued, item.Quantity, book.Stock)
                     ?? CartItemInvalidReasons.ExceedsStock;
        return new InvalidCheckoutItemsException(
            [new InvalidCheckoutItem(item.BookId, book.Title, reason, item.Quantity, book.Stock)]);
    }

    private async Task<(Coupon Coupon, decimal Discount)> ApplyCouponAsync(
        string code, Guid userId, decimal subtotal, DateTime now, CancellationToken cancellationToken)
    {
        // Khóa dòng coupon trước khi đánh giá: admin sửa/tắt/xóa coupon phải xếp hàng sau checkout này (hoặc trước nó),
        // nên điều kiện kiểm tra và số tiền giảm luôn tính trên đúng bản đang có hiệu lực. Bỏ query filter vì SQL đã tự loại coupon đã xóa.
        var coupon = await db.Coupons
                         .FromSqlInterpolated($"""SELECT * FROM "Coupons" WHERE "Code" = {code} AND NOT "IsDeleted" FOR UPDATE""")
                         .IgnoreQueryFilters().AsNoTracking()
                         .SingleOrDefaultAsync(cancellationToken)
                     ?? throw new CheckoutCouponRejectedException(CouponRejectionReasons.NotFound, "Không tìm thấy mã giảm giá.");

        // Đếm lượt của user an toàn vì mọi checkout của cùng user đều đang xếp hàng sau khóa giỏ ở bước 1.
        var userUsageCount = coupon.PerUserLimit > 0
            ? await db.CouponUsages.CountAsync(u => u.CouponId == coupon.Id && u.UserId == userId, cancellationToken)
            : 0;

        var evaluation = CouponEvaluator.Evaluate(coupon, subtotal, userUsageCount, now);
        if (!evaluation.IsValid)
            throw new CheckoutCouponRejectedException(evaluation.Reason!, evaluation.Message!);

        // Vẫn tăng nguyên tử có điều kiện (AGENTS 5.2) làm chốt chặn cuối cho UsageLimit, dù dòng đã bị khóa.
        var incremented = await db.Coupons
            .Where(c => c.Id == coupon.Id && (c.UsageLimit == null || c.UsedCount < c.UsageLimit))
            .ExecuteUpdateAsync(s => s
                .SetProperty(c => c.UsedCount, c => c.UsedCount + 1)
                .SetProperty(c => c.UpdatedAt, now), cancellationToken);
        if (incremented == 0)
            throw new CheckoutCouponRejectedException(
                CouponRejectionReasons.UsageLimitReached, "Mã giảm giá đã hết lượt sử dụng.");

        return (coupon, evaluation.Discount);
    }

    /// <summary>Upsert nguyên tử: dòng của ngày bị khóa tới commit nên hai checkout không bao giờ nhận cùng số, và rollback không để lại lỗ hổng. Chỉ gọi ở bước cuối.</summary>
    private async Task<string> NextOrderNumberAsync(DateTime now, CancellationToken cancellationToken)
    {
        var date = OrderNumberFormat.VietnamDate(now);
        var sequence = await db.Database.SqlQuery<int>($"""
            INSERT INTO "OrderNumberCounters" ("Date", "LastValue") VALUES ({date}, 1)
            ON CONFLICT ("Date") DO UPDATE SET "LastValue" = "OrderNumberCounters"."LastValue" + 1
            RETURNING "LastValue" AS "Value"
            """).ToListAsync(cancellationToken);
        return OrderNumberFormat.Format(date, sequence.Single());
    }

    private sealed record UserContact(string Email, string FullName);

    private void EnqueueConfirmationEmail(UserContact user, Order order)
    {
        emailOutbox.Enqueue(
            user.Email,
            $"BookStore - Đặt hàng thành công {order.OrderNumber}",
            OrderPlacedTemplate,
            new Dictionary<string, string>
            {
                ["FullName"] = user.FullName,
                ["OrderNumber"] = order.OrderNumber,
                ["Items"] = string.Join("; ", order.Items.Select(i => $"{i.BookTitleSnapshot} x{i.Quantity}")),
                ["Subtotal"] = FormatMoney(order.Subtotal),
                ["Discount"] = FormatMoney(order.DiscountAmount),
                ["ShippingFee"] = FormatMoney(order.ShippingFee),
                ["Total"] = FormatMoney(order.Total),
                ["Receiver"] = $"{order.ReceiverName} - {order.ReceiverPhone}",
                ["ShippingAddress"] = $"{order.Street}, {order.Ward}, {order.District}, {order.Province}",
            });
    }

    // Định dạng cố định (dấu chấm ngăn nghìn) để không phụ thuộc culture/ICU của máy chạy.
    private static string FormatMoney(decimal amount) =>
        amount.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '.') + "đ";
}
