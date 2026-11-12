namespace BookStore.Application.Reviews;

/// <summary>Nội dung tạo hoặc sửa review: rating 1–5, nhận xét tùy chọn (tối đa 2000 ký tự sau khi trim).</summary>
public record ReviewRequest(int Rating, string? Comment);
