namespace BookStore.Application.Auth;

public class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>Trang frontend nhận token xác nhận; token được thêm vào query <c>token</c>.</summary>
    public string ConfirmEmailUrl { get; set; } = "http://localhost:3000/confirm-email";

    public TimeSpan ConfirmEmailTokenLifetime { get; set; } = TimeSpan.FromHours(24);
}
