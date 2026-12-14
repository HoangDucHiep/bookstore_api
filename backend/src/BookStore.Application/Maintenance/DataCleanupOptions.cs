namespace BookStore.Application.Maintenance;

/// <summary>Cấu hình job dọn dữ liệu cũ (section "Cleanup"). Mọi giá trị phải lớn hơn 0.</summary>
public class DataCleanupOptions
{
    public const string SectionName = "Cleanup";
    public const int MaxBatchSize = 5000;

    /// <summary>Chu kỳ chạy job (phút).</summary>
    public double IntervalMinutes { get; set; } = 60;

    /// <summary>Số dòng tối đa xử lý mỗi lô; job lặp lô tiếp theo tới khi hết dữ liệu cần dọn.</summary>
    public int BatchSize { get; set; } = 500;

    /// <summary>Số ngày giữ RefreshToken và EmailToken sau khi hết hạn (hoặc đã dùng, với EmailToken).</summary>
    public int TokenRetentionDays { get; set; } = 7;

    public int OutboxSentRetentionDays { get; set; } = 30;
    public int OutboxFailedRetentionDays { get; set; } = 90;

    /// <summary>Số ngày giữ Book/Coupon đã xóa mềm trước khi xóa hẳn.</summary>
    public int SoftDeleteRetentionDays { get; set; } = 30;

    /// <summary>Attempt thanh toán Pending quá số giờ này (mà đơn không còn chờ thanh toán) sẽ chuyển sang Expired.</summary>
    public int StalePaymentHours { get; set; } = 24;

    public bool IsValid() =>
        IntervalMinutes > 0
        && BatchSize is > 0 and <= MaxBatchSize
        && TokenRetentionDays > 0
        && OutboxSentRetentionDays > 0
        && OutboxFailedRetentionDays > 0
        && SoftDeleteRetentionDays > 0
        && StalePaymentHours > 0;
}
