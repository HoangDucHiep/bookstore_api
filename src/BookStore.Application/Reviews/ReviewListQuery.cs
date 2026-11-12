namespace BookStore.Application.Reviews;

/// <summary>Sort: newest (mặc định) hoặc rating (sao cao trước, cùng sao thì mới trước).</summary>
public record ReviewListQuery(int Page = 1, int PageSize = 20, string? Sort = null);
