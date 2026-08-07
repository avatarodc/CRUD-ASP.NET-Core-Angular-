using FluentValidation;
using GestionProduits.Produits.Api.Models.DTOs;

namespace GestionProduits.Produits.Api.Validators;

public class CreateProduitDtoValidator : AbstractValidator<CreateProduitDto>
{
    public CreateProduitDtoValidator()
    {
        RuleFor(x => x.Nom).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Prix).GreaterThan(0);
        RuleFor(x => x.Quantite).GreaterThanOrEqualTo(0);
    }
}

public class UpdateProduitDtoValidator : AbstractValidator<UpdateProduitDto>
{
    public UpdateProduitDtoValidator()
    {
        RuleFor(x => x.Nom).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Prix).GreaterThan(0);
        RuleFor(x => x.Quantite).GreaterThanOrEqualTo(0);
    }
}
