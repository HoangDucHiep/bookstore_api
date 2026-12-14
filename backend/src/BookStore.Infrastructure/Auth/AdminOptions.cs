namespace BookStore.Infrastructure.Auth;

public class AdminOptions
{
    public const string SectionName = "Admin";

    /// <summary>Để trống thì không seed Admin.</summary>
    public string? Email { get; set; }

    public string? Password { get; set; }
}
