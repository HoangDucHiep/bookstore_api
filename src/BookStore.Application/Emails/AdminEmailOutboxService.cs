using BookStore.Application.Catalog;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Common.Models;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Emails;

public class AdminEmailOutboxService(IAppDbContext db) : IAdminEmailOutboxService
{
    public Task<PagedResult<AdminEmailOutboxItemResponse>> ListAsync(AdminEmailOutboxQuery query, CancellationToken cancellationToken)
    {
        var emails = db.EmailOutbox.AsNoTracking();

        if (query.Status is { } status)
            emails = emails.Where(e => e.Status == status);

        return emails
            .OrderByDescending(e => e.ScheduledAt).ThenBy(e => e.Id)
            .Select(e => new AdminEmailOutboxItemResponse(
                e.Id, e.ToEmail, e.Subject, e.TemplateName, e.Status, e.RetryCount, e.LastError, e.ScheduledAt, e.SentAt))
            .ToPagedResultAsync(query.Page, query.PageSize, cancellationToken);
    }
}
