namespace BookStore.Application.Common.Interfaces;

public interface IEmailOutbox
{
    /// <summary>
    /// Render template và thêm email vào outbox. KHÔNG tự lưu: email được commit cùng
    /// SaveChanges/transaction của nghiệp vụ gọi nó.
    /// </summary>
    void Enqueue(string to, string subject, string templateName, IReadOnlyDictionary<string, string> data);
}
