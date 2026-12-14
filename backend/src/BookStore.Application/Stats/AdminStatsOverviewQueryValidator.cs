using FluentValidation;

namespace BookStore.Application.Stats;

public class AdminStatsOverviewQueryValidator : AbstractValidator<AdminStatsOverviewQuery>
{
    public AdminStatsOverviewQueryValidator()
    {
        RuleFor(x => x.LowStockThreshold).InclusiveBetween(0, 1000);
        RuleFor(x => x.LowStockLimit).InclusiveBetween(1, 50);
    }
}
