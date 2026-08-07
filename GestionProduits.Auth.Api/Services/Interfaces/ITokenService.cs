using GestionProduits.Auth.Api.Models.Entities;

namespace GestionProduits.Auth.Api.Services.Interfaces;

public interface ITokenService
{
    string GenerateAccessToken(User user);
    string GenerateRefreshToken();
}
