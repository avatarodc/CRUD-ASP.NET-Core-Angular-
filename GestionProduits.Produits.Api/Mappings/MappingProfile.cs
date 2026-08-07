using AutoMapper;
using GestionProduits.Produits.Api.Models.DTOs;
using GestionProduits.Produits.Api.Models.Entities;

namespace GestionProduits.Produits.Api.Mappings;

public class MappingProfile : Profile
{
    public MappingProfile()
    {
        CreateMap<Produit, ProduitDto>();
        CreateMap<CreateProduitDto, Produit>();
        CreateMap<UpdateProduitDto, Produit>();
    }
}
