namespace BookStore.Application.Auth;

public record RegisterResponse(Guid UserId, string Email, string Message);
