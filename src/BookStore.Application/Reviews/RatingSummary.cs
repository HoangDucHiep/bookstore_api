using BookStore.Domain.Reviews;

namespace BookStore.Application.Reviews;

/// <summary>
/// Điểm trung bình, số review hiển thị và phân bố số sao 1..5 (luôn đủ 5 khóa). Chỉ tính review không bị ẩn.
/// Quy tắc làm tròn: trung bình = tổng sao / số review, làm tròn 2 chữ số thập phân theo kiểu xa số 0 (4.125 thành 4.13); không có review thì 0.
/// </summary>
public record RatingSummary(decimal AverageRating, int ReviewCount, IReadOnlyDictionary<int, int> Distribution)
{
    public const int AverageDecimals = 2;

    public static RatingSummary FromDistribution(IEnumerable<KeyValuePair<int, int>> countsByRating)
    {
        var distribution = Enumerable.Range(Review.MinRating, Review.MaxRating - Review.MinRating + 1)
            .ToDictionary(star => star, _ => 0);
        foreach (var (rating, count) in countsByRating)
        {
            if (!distribution.ContainsKey(rating))
                throw new ArgumentOutOfRangeException(nameof(countsByRating), $"Điểm đánh giá {rating} nằm ngoài phạm vi.");
            distribution[rating] += count;
        }

        var reviewCount = distribution.Values.Sum();
        var starTotal = distribution.Sum(d => (long)d.Key * d.Value);
        var average = reviewCount == 0
            ? 0m
            : Math.Round(starTotal / (decimal)reviewCount, AverageDecimals, MidpointRounding.AwayFromZero);

        return new RatingSummary(average, reviewCount, distribution);
    }
}
