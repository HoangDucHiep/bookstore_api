using BookStore.Domain.Common;

namespace BookStore.Domain.Coupons;

/// <summary>
/// Mã giảm giá áp lên subtotal của Order (không áp lên phí ship). Xóa là xóa mềm để CouponUsage/Order cũ vẫn tham chiếu được.
/// <see cref="UsageLimit"/> null = không giới hạn tổng lượt; <see cref="PerUserLimit"/> 0 = không giới hạn theo user.
/// </summary>
public class Coupon
{
    public const int CodeMinLength = 3;
    public const int CodeMaxLength = 32;
    public const decimal MaxMoney = 999_999_999_999m;

    private Coupon() { }

    public Guid Id { get; private set; }
    public string Code { get; private set; } = "";
    public CouponType Type { get; private set; }
    public decimal Value { get; private set; }
    public decimal MinOrderAmount { get; private set; }
    public decimal? MaxDiscountAmount { get; private set; }
    public int? UsageLimit { get; private set; }
    public int UsedCount { get; private set; }
    public int PerUserLimit { get; private set; }
    public DateTime StartsAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public bool IsActive { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static Coupon Create(
        string code, CouponType type, decimal value, decimal minOrderAmount, decimal? maxDiscountAmount,
        int? usageLimit, int perUserLimit, DateTime startsAt, DateTime expiresAt, bool isActive, DateTime now)
    {
        var coupon = new Coupon { Id = Guid.NewGuid(), CreatedAt = now };
        coupon.Update(code, type, value, minOrderAmount, maxDiscountAmount, usageLimit, perUserLimit, startsAt, expiresAt, isActive, now);
        return coupon;
    }

    public void Update(
        string code, CouponType type, decimal value, decimal minOrderAmount, decimal? maxDiscountAmount,
        int? usageLimit, int perUserLimit, DateTime startsAt, DateTime expiresAt, bool isActive, DateTime now)
    {
        var normalized = CouponCode.Normalize(code);
        if (normalized.Length is < CodeMinLength or > CodeMaxLength)
            throw new DomainException($"Mã coupon phải dài {CodeMinLength}-{CodeMaxLength} ký tự.");
        if (!Enum.IsDefined(type))
            throw new DomainException("Loại coupon không hợp lệ.");
        if (type == CouponType.Percent && (value < 1 || value > 100))
            throw new DomainException("Coupon phần trăm phải có giá trị từ 1 đến 100.");
        if (type == CouponType.FixedAmount && value <= 0)
            throw new DomainException("Coupon số tiền cố định phải có giá trị lớn hơn 0.");
        if (value != decimal.Truncate(value) || minOrderAmount != decimal.Truncate(minOrderAmount)
            || (maxDiscountAmount is { } m && m != decimal.Truncate(m)))
            throw new DomainException("Số tiền phải là số đồng nguyên.");
        if (value > MaxMoney || minOrderAmount > MaxMoney || maxDiscountAmount > MaxMoney)
            throw new DomainException("Số tiền vượt quá giới hạn cho phép.");
        if (minOrderAmount < 0)
            throw new DomainException("Giá trị đơn tối thiểu không được âm.");
        if (maxDiscountAmount is not null && (type != CouponType.Percent || maxDiscountAmount <= 0))
            throw new DomainException("Mức giảm tối đa chỉ áp dụng cho coupon phần trăm và phải lớn hơn 0.");
        if (usageLimit < 0 || perUserLimit < 0)
            throw new DomainException("Giới hạn lượt dùng không được âm.");
        if (usageLimit is { } limit && limit < UsedCount)
            throw new DomainException("Giới hạn lượt dùng không được nhỏ hơn số lượt đã dùng.");
        if (expiresAt <= startsAt)
            throw new DomainException("Thời điểm hết hạn phải sau thời điểm bắt đầu.");

        Code = normalized;
        Type = type;
        Value = value;
        MinOrderAmount = minOrderAmount;
        MaxDiscountAmount = maxDiscountAmount;
        UsageLimit = usageLimit;
        PerUserLimit = perUserLimit;
        StartsAt = startsAt;
        ExpiresAt = expiresAt;
        IsActive = isActive;
        UpdatedAt = now;
    }

    public void SoftDelete(DateTime now)
    {
        IsDeleted = true;
        IsActive = false;
        DeletedAt = now;
        UpdatedAt = now;
    }
}
