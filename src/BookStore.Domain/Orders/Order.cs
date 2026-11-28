using BookStore.Domain.Common;

namespace BookStore.Domain.Orders;

/// <summary>
/// Cam kết mua hàng của một Customer. Mọi số tiền là đồng nguyên và do server chốt:
/// <c>Total = Subtotal - DiscountAmount + ShippingFee</c>. Chuyển trạng thái đi qua các method nghiệp vụ bên dưới; IPN và job hết hạn thuộc ticket khác.
/// </summary>
public class Order
{
    public const int NoteMaxLength = 500;

    private readonly List<OrderItem> _items = [];

    private Order() { }

    public Guid Id { get; private set; }
    public string OrderNumber { get; private set; } = "";
    public Guid UserId { get; private set; }
    public OrderStatus Status { get; private set; }
    public PaymentMethod PaymentMethod { get; private set; }
    public PaymentStatus PaymentStatus { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal ShippingFee { get; private set; }
    public decimal Total { get; private set; }
    public Guid? CouponId { get; private set; }
    public string? CouponCode { get; private set; }
    public string ReceiverName { get; private set; } = "";
    public string ReceiverPhone { get; private set; } = "";
    public string Province { get; private set; } = "";
    public string District { get; private set; } = "";
    public string Ward { get; private set; } = "";
    public string Street { get; private set; } = "";
    public string? Note { get; private set; }
    public DateTime? ExpiresAt { get; private set; }
    public DateTime? PaidAt { get; private set; }
    public DateTime? CancelledAt { get; private set; }
    public string? CancelReason { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public IReadOnlyCollection<OrderItem> Items => _items;

    /// <summary>
    /// Gán mã đơn đúng một lần. Tách khỏi <see cref="PlaceCod"/> vì mã lấy từ bộ đếm có khóa giữ tới commit,
    /// nên checkout chỉ lấy nó ở bước cuối cùng.
    /// </summary>
    public void AssignOrderNumber(string orderNumber)
    {
        if (string.IsNullOrWhiteSpace(orderNumber))
            throw new DomainException("Mã đơn không được để trống.");
        if (OrderNumber.Length != 0)
            throw new DomainException("Đơn đã có mã.");
        OrderNumber = orderNumber;
    }

    /// <summary>COD: tạo đơn Processing + Unpaid ngay (không có bước admin xác nhận).</summary>
    public static Order PlaceCod(
        Guid userId, IReadOnlyCollection<OrderLine> lines, decimal discountAmount, decimal shippingFee,
        Guid? couponId, string? couponCode, ShippingAddressSnapshot address, string? note, DateTime now) =>
        Place(userId, lines, discountAmount, shippingFee, couponId, couponCode, address, note, now,
            PaymentMethod.COD, OrderStatus.Processing, null);

    /// <summary>
    /// VNPay: tạo đơn Pending + Unpaid, chờ IPN. <paramref name="expiresAt"/> chốt một lần từ lúc tạo đơn (PRD) và không bao giờ đổi
    /// khi thanh toán lại; <c>vnp_ExpireDate</c> lấy đúng giá trị này.
    /// </summary>
    public static Order PlaceVnPay(
        Guid userId, IReadOnlyCollection<OrderLine> lines, decimal discountAmount, decimal shippingFee,
        Guid? couponId, string? couponCode, ShippingAddressSnapshot address, string? note, DateTime now, DateTime expiresAt)
    {
        if (expiresAt <= now)
            throw new DomainException("Hạn thanh toán phải sau thời điểm tạo đơn.");
        return Place(userId, lines, discountAmount, shippingFee, couponId, couponCode, address, note, now,
            PaymentMethod.VNPay, OrderStatus.Pending, expiresAt);
    }

    private static Order Place(
        Guid userId, IReadOnlyCollection<OrderLine> lines, decimal discountAmount, decimal shippingFee,
        Guid? couponId, string? couponCode, ShippingAddressSnapshot address, string? note, DateTime now,
        PaymentMethod method, OrderStatus status, DateTime? expiresAt)
    {
        if (userId == Guid.Empty)
            throw new DomainException("Người dùng không hợp lệ.");
        if (lines.Count == 0)
            throw new DomainException("Đơn hàng phải có ít nhất một sản phẩm.");
        if (lines.Select(l => l.BookId).Distinct().Count() != lines.Count)
            throw new DomainException("Mỗi sách chỉ được xuất hiện một lần trong đơn.");
        if (discountAmount < 0 || shippingFee < 0)
            throw new DomainException("Giảm giá và phí ship không được âm.");
        if (discountAmount != decimal.Truncate(discountAmount) || shippingFee != decimal.Truncate(shippingFee))
            throw new DomainException("Số tiền phải là số đồng nguyên.");
        if ((couponId is null) != (couponCode is null))
            throw new DomainException("Coupon phải có đủ cả id và mã, hoặc không có cả hai.");
        if (couponId is null && discountAmount != 0)
            throw new DomainException("Chỉ đơn có coupon mới được giảm giá.");
        if (note is { Length: > NoteMaxLength })
            throw new DomainException($"Ghi chú tối đa {NoteMaxLength} ký tự.");

        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Status = status,
            PaymentMethod = method,
            PaymentStatus = PaymentStatus.Unpaid,
            ExpiresAt = expiresAt,
            ShippingFee = shippingFee,
            DiscountAmount = discountAmount,
            CouponId = couponId,
            CouponCode = couponCode,
            ReceiverName = address.ReceiverName,
            ReceiverPhone = address.Phone,
            Province = address.Province,
            District = address.District,
            Ward = address.Ward,
            Street = address.Street,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            CreatedAt = now,
            UpdatedAt = now,
        };

        foreach (var line in lines)
            order._items.Add(OrderItem.Create(order.Id, line.BookId, line.BookTitle, line.UnitPrice, line.Quantity));

        order.Subtotal = order._items.Sum(i => i.LineTotal);
        if (discountAmount > order.Subtotal)
            throw new DomainException("Giảm giá không được vượt quá tạm tính.");
        order.Total = order.Subtotal - discountAmount + shippingFee;
        return order;
    }

    public const int CancelReasonMaxLength = 500;

    /// <summary>
    /// Hủy đơn. Customer chỉ hủy được đơn VNPay Pending và đơn COD Processing; Admin hủy được mọi đơn Pending/Processing
    /// (đơn đã Paid thì đặt Refunded để hoàn tiền thủ công ngoài hệ thống). Hoàn kho và coupon do service làm trong cùng transaction.
    /// </summary>
    public void Cancel(CancellationActor actor, string? reason, DateTime now)
    {
        if (Status is not (OrderStatus.Pending or OrderStatus.Processing))
            throw new DomainException($"Không thể hủy đơn đang ở trạng thái {Status}.");
        if (actor == CancellationActor.Customer && !IsCancellableByCustomer)
            throw new DomainException("Bạn chỉ có thể hủy đơn VNPay chưa thanh toán hoặc đơn COD đang xử lý.");
        if (reason is { Length: > CancelReasonMaxLength })
            throw new DomainException($"Lý do hủy tối đa {CancelReasonMaxLength} ký tự.");

        Status = OrderStatus.Cancelled;
        if (PaymentStatus == PaymentStatus.Paid)
            PaymentStatus = PaymentStatus.Refunded;
        CancelledAt = now;
        CancelReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        UpdatedAt = now;
    }

    private bool IsCancellableByCustomer =>
        (PaymentMethod == PaymentMethod.VNPay && Status == OrderStatus.Pending)
        || (PaymentMethod == PaymentMethod.COD && Status == OrderStatus.Processing);

    /// <summary>
    /// Đơn VNPay còn Pending, chưa trả tiền và đã quá <see cref="ExpiresAt"/>: điều kiện duy nhất để job hết hạn đơn (ORD-7).
    /// Job gọi lại hàm này sau khi đã khóa dòng Order để bỏ qua đơn vừa được trả tiền hoặc hủy song song.
    /// </summary>
    public bool IsDueForExpiry(DateTime now) =>
        PaymentMethod == PaymentMethod.VNPay
        && Status == OrderStatus.Pending
        && PaymentStatus == PaymentStatus.Unpaid
        && ExpiresAt is { } expiresAt
        && expiresAt <= now;

    /// <summary>Hệ thống: Pending → Expired khi quá hạn thanh toán. Hoàn kho và coupon do service làm trong cùng transaction.</summary>
    public void Expire(DateTime now)
    {
        if (!IsDueForExpiry(now))
            throw new DomainException("Chỉ đơn VNPay Pending chưa thanh toán và đã quá hạn mới được hết hạn.");
        Status = OrderStatus.Expired;
        UpdatedAt = now;
    }

    /// <summary>Admin: Processing → Shipping. Từ Shipping trở đi không hủy được.</summary>
    public void MarkShipping(DateTime now)
    {
        if (Status != OrderStatus.Processing)
            throw new DomainException($"Chỉ đơn đang xử lý mới chuyển sang giao hàng được (hiện là {Status}).");
        Status = OrderStatus.Shipping;
        UpdatedAt = now;
    }

    /// <summary>Admin: Shipping → Completed. Đơn COD được xác nhận đã thanh toán tại thời điểm này (PAY-5).</summary>
    public void Complete(DateTime now)
    {
        if (Status != OrderStatus.Shipping)
            throw new DomainException($"Chỉ đơn đang giao mới hoàn tất được (hiện là {Status}).");
        Status = OrderStatus.Completed;
        if (PaymentMethod == PaymentMethod.COD && PaymentStatus == PaymentStatus.Unpaid)
        {
            PaymentStatus = PaymentStatus.Paid;
            PaidAt = now;
        }
        UpdatedAt = now;
    }

    /// <summary>IPN thanh toán thành công khi đơn VNPay còn Pending: Pending → Processing, Unpaid → Paid.</summary>
    public void MarkPaid(DateTime now)
    {
        if (PaymentMethod != PaymentMethod.VNPay)
            throw new DomainException("Chỉ đơn VNPay mới được xác nhận thanh toán qua IPN.");
        if (Status != OrderStatus.Pending || PaymentStatus != PaymentStatus.Unpaid)
            throw new DomainException($"Không thể xác nhận thanh toán cho đơn {Status}/{PaymentStatus}.");
        Status = OrderStatus.Processing;
        PaymentStatus = PaymentStatus.Paid;
        PaidAt = now;
        UpdatedAt = now;
    }

    /// <summary>
    /// Thanh toán đến muộn (ADR 0001): tiền đã vào nhưng đơn đã Expired hoặc Cancelled. Giữ nguyên trạng thái đơn (không hồi sinh, không đụng kho),
    /// chỉ ghi PaymentStatus = Paid để admin thấy khoản cần hoàn tiền thủ công. Revenue loại các đơn này (RevenueRules).
    /// </summary>
    public void RecordLatePayment(DateTime now)
    {
        if (Status is not (OrderStatus.Expired or OrderStatus.Cancelled) || PaymentStatus != PaymentStatus.Unpaid)
            throw new DomainException($"Không phải thanh toán đến muộn (đơn {Status}/{PaymentStatus}).");
        PaymentStatus = PaymentStatus.Paid;
        PaidAt = now;
        UpdatedAt = now;
    }
}
