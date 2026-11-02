namespace BookStore.Application.Auth;

/// <summary>Dùng chung cho refresh và logout.</summary>
public record RefreshTokenRequest(string RefreshToken);
