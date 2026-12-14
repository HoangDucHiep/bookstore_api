using BookStore.Application.Common.Exceptions;
using BookStore.Domain.Orders;

namespace BookStore.Application.Orders;

/// <summary>
/// Điểm vào duy nhất cho <c>PUT /admin/orders/{id}/status</c>: chỉ chọn nghiệp vụ theo trạng thái đích,
/// mọi khóa, kiểm tra và hoàn kho vẫn nằm trong service fulfillment và cancellation.
/// </summary>
public class AdminOrderStatusService(
    IOrderFulfillmentService fulfillmentService, IOrderCancellationService cancellationService) : IAdminOrderStatusService
{
    public Task<OrderResponse> UpdateStatusAsync(Guid orderId, UpdateOrderStatusRequest request, CancellationToken cancellationToken) =>
        request.Status switch
        {
            OrderStatus.Shipping => fulfillmentService.ShipAsync(orderId, cancellationToken),
            OrderStatus.Completed => fulfillmentService.CompleteAsync(orderId, cancellationToken),
            OrderStatus.Cancelled => cancellationService.CancelAsAdminAsync(orderId, new CancelOrderRequest(request.Reason), cancellationToken),
            // Validator đã chặn; nhánh này giữ an toàn nếu service được gọi mà không qua validate.
            _ => throw new ValidationException(new Dictionary<string, string[]>
            {
                [nameof(UpdateOrderStatusRequest.Status)] = ["Admin chỉ chuyển được đơn sang Shipping, Completed hoặc Cancelled."],
            }),
        };
}
