namespace BookStore.Application.Reviews;

public static class ReviewSortBy
{
    public const string Newest = "newest";
    public const string Rating = "rating";

    public static bool IsValid(string? sort) =>
        string.Equals(sort, Newest, StringComparison.OrdinalIgnoreCase)
        || string.Equals(sort, Rating, StringComparison.OrdinalIgnoreCase);

    public static bool IsRating(string? sort) => string.Equals(sort, Rating, StringComparison.OrdinalIgnoreCase);
}
