namespace BookStore.Application.Common.Interfaces;

/// <summary>Gửi một email HTML. Chỉ job outbox gọi; nghiệp vụ dùng <see cref="IEmailOutbox"/>.</summary>
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken);
}
