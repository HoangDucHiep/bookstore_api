using BookStore.Application.Common.Exceptions;

namespace BookStore.Application.Orders;

/// <summary>Coupon không còn hợp lệ lúc checkout (ORD-3b): từ chối cả checkout (422) thay vì âm thầm bỏ coupon.</summary>
public class CheckoutCouponRejectedException(string reason, string message)
    : BusinessRuleException(message), IProblemExtensions
{
    public string Reason { get; } = reason;

    public IReadOnlyDictionary<string, object?> Extensions { get; } =
        new Dictionary<string, object?> { ["couponReason"] = reason };
}
