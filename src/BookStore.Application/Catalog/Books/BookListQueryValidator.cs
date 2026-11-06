using FluentValidation;

namespace BookStore.Application.Catalog.Books;

public class BookListQueryValidator : AbstractValidator<BookListQuery>
{
    public BookListQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(100).When(x => x.Search is not null);
        RuleFor(x => x.CategoryId).Must(id => id != Guid.Empty).WithMessage("CategoryId không hợp lệ.").When(x => x.CategoryId is not null);
        RuleFor(x => x.AuthorId).Must(id => id != Guid.Empty).WithMessage("AuthorId không hợp lệ.").When(x => x.AuthorId is not null);
        RuleFor(x => x.PublisherId).Must(id => id != Guid.Empty).WithMessage("PublisherId không hợp lệ.").When(x => x.PublisherId is not null);
        RuleFor(x => x.MinPrice).GreaterThanOrEqualTo(0).When(x => x.MinPrice is not null);
        RuleFor(x => x.MaxPrice).GreaterThanOrEqualTo(0).When(x => x.MaxPrice is not null);

        RuleFor(x => x)
            .Must(x => x.MinPrice!.Value <= x.MaxPrice!.Value)
            .WithName(nameof(BookListQuery.MinPrice))
            .WithMessage("Giá tối thiểu không được lớn hơn giá tối đa.")
            .When(x => x.MinPrice is not null && x.MaxPrice is not null);

        RuleFor(x => x.MinRating)
            .InclusiveBetween(0m, 5m)
            .When(x => x.MinRating is not null);

        RuleFor(x => x.SortBy)
            .Must(BookSortBy.IsValid)
            .WithMessage("Kiểu sắp xếp không hợp lệ. Hỗ trợ: newest, price_asc, price_desc, bestselling, rating.")
            .When(x => !string.IsNullOrWhiteSpace(x.SortBy));
    }
}
