namespace BookStore.Application.Orders;

public interface ICheckoutService
{
    /// <summary>Biến toàn bộ giỏ hàng thành một đơn COD trong một transaction; thất bại thì rollback toàn bộ.</summary>
    Task<OrderResponse> CheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken);
}
