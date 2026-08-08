namespace GestionProduits.Auth.Api.Services.Interfaces;

public interface IKeycloakService
{
    Task<KeycloakTokenResult?> LoginAsync(string email, string password);
    Task<(bool Success, Guid? ActualId, string? Error)> RegisterAsync(Guid id, string firstName, string lastName, string email, string password);
    Task<KeycloakTokenResult?> RefreshAsync(string refreshToken);
    Task LogoutAsync(string refreshToken);
}

public record KeycloakTokenResult(string AccessToken, string RefreshToken, int ExpiresIn);
