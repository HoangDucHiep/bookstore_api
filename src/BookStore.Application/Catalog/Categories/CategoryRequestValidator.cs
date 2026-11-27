using System.Text.RegularExpressions;
using FluentValidation;

namespace BookStore.Application.Catalog.Categories;

public partial class CategoryRequestValidator : AbstractValidator<CategoryRequest>
{
    public CategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);

        RuleFor(x => x.Slug)
            .Must(s => s!.Trim().Length <= 120)
            .WithMessage("Slug tối đa 120 ký tự.")
            .Must(s => SlugPattern().IsMatch(s!.Trim()))
            .WithMessage("Slug chỉ được chứa chữ cái không dấu, chữ số và dấu gạch ngang.")
            .When(x => !string.IsNullOrWhiteSpace(x.Slug));

        RuleFor(x => x.Name)
            .Must(name => !string.IsNullOrWhiteSpace(SlugGenerator.FromName(name)))
            .WithMessage("Tên danh mục phải có ít nhất một chữ cái hoặc chữ số để tạo slug.")
            .When(x => string.IsNullOrWhiteSpace(x.Slug) && !string.IsNullOrWhiteSpace(x.Name));
    }

    [GeneratedRegex("^[a-zA-Z0-9]+(?:-[a-zA-Z0-9]+)*$")]
    private static partial Regex SlugPattern();
}
