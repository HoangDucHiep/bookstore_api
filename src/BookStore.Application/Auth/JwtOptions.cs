namespace BookStore.Application.Auth;

public class JwtOptions
{
    public const string SectionName = "Jwt";
    public const int MinSecretLength = 32;

    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";

    /// <summary>Khóa ký HS256, tối thiểu 32 ký tự. Chỉ cấp qua User Secrets / biến môi trường.</summary>
    public string Secret { get; set; } = "";

    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
}
