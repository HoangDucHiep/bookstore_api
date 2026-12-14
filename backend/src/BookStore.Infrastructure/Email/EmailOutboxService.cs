using BookStore.Application.Common.Interfaces;
using BookStore.Domain.Email;
using BookStore.Infrastructure.Persistence;

namespace BookStore.Infrastructure.Email;

public class EmailOutboxService(AppDbContext db, EmailTemplateRenderer renderer, IClock clock) : IEmailOutbox
{
    public void Enqueue(string to, string subject, string templateName, IReadOnlyDictionary<string, string> data)
    {
        var body = renderer.Render(templateName, data);
        db.EmailOutbox.Add(EmailOutbox.Create(to, subject, body, templateName, clock.UtcNow));
    }
}
