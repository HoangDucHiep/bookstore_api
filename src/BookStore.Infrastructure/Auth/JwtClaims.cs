namespace BookStore.Infrastructure.Auth;

/// <summary>Tên claim dùng trong access token (không để .NET đổi sang URI dài của WS-Federation).</summary>
public static class JwtClaims
{
    public const string Role = "role";
}
