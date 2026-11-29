using BookStore.Domain.Email;

namespace BookStore.Application.Emails;

/// <summary>Tham số lọc theo trạng thái và phân trang danh sách email outbox cho Admin.</summary>
public record AdminEmailOutboxQuery(int Page = 1, int PageSize = 20, EmailStatus? Status = null);
