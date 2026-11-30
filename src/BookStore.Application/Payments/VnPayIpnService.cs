using System.Globalization;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Orders;
using BookStore.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStore.Application.Payments;

/// <summary>
/// IPN là nguồn sự thật duy nhất đổi trạng thái thanh toán (PAY-3, PAY-4). Thứ tự: verify chữ ký → tìm giao dịch theo vnp_TxnRef →
/// khóa Order (trước mọi thứ khác, để IPN song song, hủy và job hết hạn xếp hàng) → so số tiền → idempotent → cập nhật → commit.
/// Kết quả luôn là một cặp RspCode/Message của VNPay; lỗi không lường trước trả 99 để VNPay gọi lại.
/// </summary>
public class VnPayIpnService(
    IAppDbContext db,
    IClock clock,
    IVnPayService vnPay,
    IEmailOutbox emailOutbox,
    ILogger<VnPayIpnService> logger) : IVnPayIpnService
{
    private const string PaymentSucceededTemplate = "generic";

    public async Task<VnPayIpnResult> HandleAsync(
        IReadOnlyList<KeyValuePair<string, string?>> query, CancellationToken cancellationToken)
    {
        try
        {
            return await ProcessAsync(query, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Không để lộ chi tiết cho VNPay; 99 khiến VNPay gọi lại nên một lỗi tạm thời (deadlock, mất kết nối) sẽ tự lành.
            logger.LogError(ex, "IPN VNPay gặp lỗi không lường trước.");
            return VnPayIpnResult.UnknownError;
        }
    }

    private async Task<VnPayIpnResult> ProcessAsync(
        IReadOnlyList<KeyValuePair<string, string?>> query, CancellationToken cancellationToken)
    {
        if (!vnPay.IsConfigured)
        {
            logger.LogWarning("Nhận IPN VNPay nhưng VNPay chưa được cấu hình.");
            return VnPayIpnResult.UnknownError;
        }

        if (!vnPay.VerifySignature(query))
        {
            logger.LogWarning("IPN VNPay bị từ chối: chữ ký không hợp lệ.");
            return VnPayIpnResult.InvalidSignature;
        }

        var callback = VnPayCallback.TryParse(query);
        if (callback is null)
        {
            logger.LogWarning("IPN VNPay bị từ chối: thiếu hoặc sai định dạng vnp_TxnRef/vnp_Amount/vnp_ResponseCode.");
            return VnPayIpnResult.UnknownError;
        }

        var rawData = VnPayCallback.ToRawJson(query);
        var now = clock.UtcNow;

        // Exception trước commit làm transaction bị dispose chưa commit = rollback toàn bộ.
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);

        var orderId = await db.PaymentTransactions.AsNoTracking()
            .Where(p => p.TxnRef == callback.TxnRef)
            .Select(p => (Guid?)p.OrderId)
            .SingleOrDefaultAsync(cancellationToken);
        if (orderId is null)
        {
            logger.LogWarning("IPN VNPay cho TxnRef {TxnRef} không có giao dịch tương ứng.", callback.TxnRef);
            return VnPayIpnResult.OrderNotFound;
        }

        // Khóa Order TRƯỚC rồi mới đọc giao dịch: IPN song song cùng TxnRef sẽ chờ ở đây và thấy kết quả đã commit.
        var order = await db.LockOrderForUpdateAsync(orderId.Value, null, cancellationToken);
        var attempt = await db.PaymentTransactions.SingleAsync(p => p.TxnRef == callback.TxnRef, cancellationToken);

        if (callback.Amount % 100 != 0 || callback.Amount / 100 != order.Total)
        {
            logger.LogWarning(
                "IPN VNPay sai số tiền cho TxnRef {TxnRef}: nhận {Received}, đơn {OrderNumber} cần {Expected}.",
                callback.TxnRef, callback.Amount / 100m, order.OrderNumber, order.Total);
            attempt.RecordRawData(rawData);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(CancellationToken.None);
            return VnPayIpnResult.InvalidAmount;
        }

        // Attempt Expired (job dọn dẹp) vẫn được xử lý: IPN thành công đến muộn không được bị bỏ qua (ADR 0001).
        if (attempt.IsProcessed)
            return VnPayIpnResult.AlreadyConfirmed;

        if (callback.IsSuccess)
        {
            attempt.MarkSucceeded(callback.TransactionNo, callback.ResponseCode, callback.BankCode, callback.PayDateUtc, rawData);
            await ApplySuccessAsync(order, attempt, now, cancellationToken);
        }
        else
        {
            // Thất bại: chỉ ghi nhận trên giao dịch; đơn giữ Pending để khách thanh toán lại tới ExpiresAt (PRD).
            attempt.MarkFailed(callback.TransactionNo, callback.ResponseCode, callback.BankCode, callback.PayDateUtc, rawData);
            logger.LogInformation(
                "IPN VNPay thất bại cho đơn {OrderNumber}, TxnRef {TxnRef}, mã {ResponseCode}.",
                order.OrderNumber, callback.TxnRef, callback.ResponseCode);
        }

        await db.SaveChangesAsync(cancellationToken);
        // Không truyền token khi commit: hủy request đúng lúc này không được để lại trạng thái commit mập mờ.
        await transaction.CommitAsync(CancellationToken.None);
        return VnPayIpnResult.Success;
    }

    private async Task ApplySuccessAsync(Order order, PaymentTransaction attempt, DateTime now, CancellationToken cancellationToken)
    {
        if (order is { Status: OrderStatus.Pending, PaymentStatus: PaymentStatus.Unpaid })
        {
            order.MarkPaid(now);
            await EnqueuePaymentEmailAsync(order, cancellationToken);
            logger.LogInformation("Đơn {OrderNumber} đã thanh toán qua VNPay (TxnRef {TxnRef}).", order.OrderNumber, attempt.TxnRef);
            return;
        }

        if (order is { Status: OrderStatus.Expired or OrderStatus.Cancelled, PaymentStatus: PaymentStatus.Unpaid })
        {
            // ADR 0001: không hồi sinh đơn, không đụng kho/coupon (đã hoàn đúng một lần khi hủy/hết hạn); chỉ ghi nhận tiền đã vào.
            var status = order.Status;
            order.RecordLatePayment(now);
            logger.LogWarning(
                "Thanh toán đến muộn: đơn {OrderNumber} đang {Status} nhưng VNPay đã thu {Amount} (TxnRef {TxnRef}). Cần hoàn tiền thủ công.",
                order.OrderNumber, status, attempt.Amount, attempt.TxnRef);
            return;
        }

        // Đơn đã Paid (khách trả hai lần bằng hai attempt) hoặc đã Refunded: giữ nguyên đơn, chỉ cảnh báo để hoàn tiền.
        logger.LogWarning(
            "Thanh toán thừa cho đơn {OrderNumber} ({Status}/{PaymentStatus}), TxnRef {TxnRef}, số tiền {Amount}. Cần hoàn tiền thủ công.",
            order.OrderNumber, order.Status, order.PaymentStatus, attempt.TxnRef, attempt.Amount);
    }

    private async Task EnqueuePaymentEmailAsync(Order order, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == order.UserId)
            .Select(u => new { u.Email, u.FullName })
            .SingleAsync(cancellationToken);
        var total = order.Total.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '.') + "đ";

        emailOutbox.Enqueue(
            user.Email,
            $"BookStore - Thanh toán đơn hàng {order.OrderNumber} thành công",
            PaymentSucceededTemplate,
            new Dictionary<string, string>
            {
                ["Title"] = "Thanh toán thành công",
                ["Message"] = $"Xin chào {user.FullName}, BookStore đã nhận thanh toán {total} cho đơn {order.OrderNumber}. Đơn hàng đang được xử lý.",
            });
    }
}
