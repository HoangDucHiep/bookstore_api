namespace BookStore.Application.Reviews;

/// <summary>Nội dung tạo hoặc sửa review: rating 1–5, tiêu đề tùy chọn (tối đa 200 ký tự), nội dung tùy chọn (tối đa 2000 ký tự), tính sau khi trim.</summary>
public record ReviewRequest(int Rating, string? Title, string? Content);
