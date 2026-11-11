using FluentValidation;

namespace BookStore.Application.Stats;

public class RevenueStatsQueryValidator : AbstractValidator<RevenueStatsQuery>
{
    public RevenueStatsQueryValidator()
    {
        RuleFor(x => x.From).NotNull().WithMessage("Thiếu ngày bắt đầu (from).");
        RuleFor(x => x.To).NotNull().WithMessage("Thiếu ngày kết thúc (to).");
        RuleFor(x => x.GroupBy).IsInEnum().WithMessage("groupBy phải là Day hoặc Month.");
        RuleFor(x => x).Must(x => x.From!.Value <= x.To!.Value)
            .WithName("to").WithMessage("Ngày kết thúc phải sau hoặc bằng ngày bắt đầu.")
            .When(x => x.From is not null && x.To is not null);
        RuleFor(x => x).Must(x => x.To!.Value.DayNumber - x.From!.Value.DayNumber + 1 <= RevenueStatsQuery.MaxRangeDays)
            .WithName("to").WithMessage($"Khoảng thời gian tối đa {RevenueStatsQuery.MaxRangeDays} ngày.")
            .When(x => x.From is not null && x.To is not null && x.From <= x.To);
    }
}
