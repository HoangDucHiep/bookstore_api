using System.Text.RegularExpressions;
using FluentValidation;

namespace BookStore.Application.Catalog.Books;

public partial class BookRequestValidator : AbstractValidator<BookRequest>
{
    private const decimal MaxPrice = 999_999_999_999m;

    public BookRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(300);

        RuleFor(x => x.Title)
            .Must(title => !string.IsNullOrWhiteSpace(SlugGenerator.FromName(title)))
            .WithMessage("Tiêu đề phải có ít nhất một chữ cái hoặc chữ số để tạo slug.")
            .When(x => string.IsNullOrWhiteSpace(x.Slug) && !string.IsNullOrWhiteSpace(x.Title));

        RuleFor(x => x.Slug)
            .Must(s => s!.Trim().Length <= 320)
            .WithMessage("Slug tối đa 320 ký tự.")
            .Must(s => SlugPattern().IsMatch(s!.Trim()))
            .WithMessage("Slug chỉ được chứa chữ cái không dấu, chữ số và dấu gạch ngang.")
            .When(x => !string.IsNullOrWhiteSpace(x.Slug));

        RuleFor(x => x.Isbn)
            .Must(isbn => IsbnPattern().IsMatch(isbn!.Trim()))
            .WithMessage("ISBN phải gồm 10 hoặc 13 chữ số (cho phép dấu gạch ngang/khoảng trắng; ISBN-10 có thể kết thúc bằng X).")
            .When(x => !string.IsNullOrWhiteSpace(x.Isbn));

        RuleFor(x => x.Description).MaximumLength(5000);

        RuleFor(x => x.Price)
            .InclusiveBetween(0, MaxPrice)
            .Must(IsWholeAmount).WithMessage("Giá phải là số nguyên (VND).");

        RuleFor(x => x.DiscountPrice)
            .Must(d => d!.Value >= 0).WithMessage("Giá khuyến mãi không được âm.")
            .Must(IsWholeAmount).WithMessage("Giá khuyến mãi phải là số nguyên (VND).")
            .When(x => x.DiscountPrice is not null);

        RuleFor(x => x)
            .Must(x => x.DiscountPrice!.Value < x.Price)
            .WithName(nameof(BookRequest.DiscountPrice))
            .WithMessage("Giá khuyến mãi phải thấp hơn giá gốc.")
            .When(x => x.DiscountPrice is not null);

        RuleFor(x => x.Stock).GreaterThanOrEqualTo(0);
        RuleFor(x => x.PublishedYear).InclusiveBetween(1000, 3000).When(x => x.PublishedYear is not null);
        RuleFor(x => x.Pages).GreaterThan(0).When(x => x.Pages is not null);

        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.PublisherId).NotEmpty();

        RuleFor(x => x.AuthorIds).NotEmpty().WithMessage("Sách phải có ít nhất một tác giả.");
        RuleFor(x => x.AuthorIds)
            .Must(ids => ids.Count <= 20).WithMessage("Một sách tối đa 20 tác giả.")
            .When(x => x.AuthorIds is not null);
        RuleForEach(x => x.AuthorIds).NotEmpty();
    }

    private static bool IsWholeAmount(decimal value) => value == Math.Truncate(value);

    private static bool IsWholeAmount(decimal? value) => value is null || IsWholeAmount(value.Value);

    [GeneratedRegex("^[a-zA-Z0-9]+(?:-[a-zA-Z0-9]+)*$")]
    private static partial Regex SlugPattern();

    [GeneratedRegex(@"^(?:\d[- ]?){9}[\dXx]$|^(?:\d[- ]?){12}\d$")]
    private static partial Regex IsbnPattern();
}
