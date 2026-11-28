using BookStore.Application.Common.Models;

namespace BookStore.Application.Reviews;

/// <summary>Một trang review hiển thị (mới nhất trước) kèm điểm trung bình, số review và phân bố sao của toàn bộ review hiển thị.</summary>
public record BookReviewsResponse(PagedResult<ReviewResponse> Reviews, RatingSummary Summary);
