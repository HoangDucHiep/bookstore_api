namespace BookStore.Application.Auth;

public record AccessToken(string Value, DateTime ExpiresAt);
