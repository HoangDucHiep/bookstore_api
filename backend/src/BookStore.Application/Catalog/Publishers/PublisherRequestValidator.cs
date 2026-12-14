using FluentValidation;

namespace BookStore.Application.Catalog.Publishers;

public class PublisherRequestValidator : AbstractValidator<PublisherRequest>
{
    public PublisherRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
    }
}
