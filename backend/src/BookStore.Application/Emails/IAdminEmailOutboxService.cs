using BookStore.Application.Common.Models;

namespace BookStore.Application.Emails;

public interface IAdminEmailOutboxService
{
    /// <summary>MAIL-4: danh sách email outbox (mới nhất trước), lọc theo trạng thái.</summary>
    Task<PagedResult<AdminEmailOutboxItemResponse>> ListAsync(AdminEmailOutboxQuery query, CancellationToken cancellationToken);
}
