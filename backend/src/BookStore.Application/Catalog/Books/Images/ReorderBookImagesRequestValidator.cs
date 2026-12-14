using BookStore.Domain.Catalog;
using FluentValidation;

namespace BookStore.Application.Catalog.Books.Images;

public class ReorderBookImagesRequestValidator : AbstractValidator<ReorderBookImagesRequest>
{
    public ReorderBookImagesRequestValidator()
    {
        RuleFor(x => x.ImageIds).NotNull().NotEmpty()
            .Must(ids => ids.Count <= BookImage.MaxPerBook).WithMessage($"Tối đa {BookImage.MaxPerBook} ảnh.")
            .Must(ids => ids.Distinct().Count() == ids.Count).WithMessage("Danh sách ảnh không được trùng.");
    }
}
