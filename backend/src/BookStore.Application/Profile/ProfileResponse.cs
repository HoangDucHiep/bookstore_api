namespace BookStore.Application.Profile;

public record ProfileResponse(
    Guid Id, string Email, string FullName, string? Phone, string? AvatarUrl, string Role, bool EmailConfirmed, DateTime CreatedAt);
