using System.Net.Http.Json;
using GestionProduits.Auth.Api.Models.DTOs;
using GestionProduits.Auth.Api.Services.Implementations;
using GestionProduits.Auth.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace GestionProduits.Auth.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IKeycloakService        _keycloak;
    private readonly IHttpClientFactory      _http;
    private readonly ILogger<AuthController> _logger;

    public AuthController(IKeycloakService keycloak, IHttpClientFactory http, ILogger<AuthController> logger)
    {
        _keycloak = keycloak;
        _http     = http;
        _logger   = logger;
    }

    [HttpPost("register")]
    public async Task<ActionResult<AuthResponseDto>> Register(RegisterDto dto)
    {
        var userId    = Guid.NewGuid();
        var firstName = dto.FirstName.Trim();
        var lastName  = dto.LastName.Trim();
        var email     = dto.Email.ToLower().Trim();
        var createdAt = DateTime.UtcNow;

        var (success, keycloakId, error) = await _keycloak.RegisterAsync(userId, firstName, lastName, email, dto.Password);
        if (!success)
            return Conflict(new { message = error ?? "Erreur lors de l'inscription" });

        // Utiliser l'UUID Keycloak réel (≠ notre userId local) pour que sub == public.users.Id
        var actualId = keycloakId!.Value;
        await SyncProfileWithUsersApi(actualId, firstName, lastName, email, "User", createdAt);

        var token = await _keycloak.LoginAsync(email, dto.Password);
        if (token is null)
            return Ok(new AuthResponseDto("", "", new UserDto(actualId, firstName, lastName, email, "User", true, createdAt)));

        var claims = KeycloakService.DecodePayload(token.AccessToken);
        return Ok(new AuthResponseDto(
            token.AccessToken,
            token.RefreshToken,
            new UserDto(actualId, firstName, lastName, email, claims.Role, true, createdAt)));
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponseDto>> Login(LoginDto dto)
    {
        var token = await _keycloak.LoginAsync(dto.Email.ToLower(), dto.Password);
        if (token is null)
            return Unauthorized(new { message = "Email ou mot de passe incorrect" });

        var claims = KeycloakService.DecodePayload(token.AccessToken);
        return Ok(new AuthResponseDto(
            token.AccessToken,
            token.RefreshToken,
            new UserDto(claims.Id, claims.FirstName, claims.LastName, claims.Email, claims.Role, true, DateTime.UtcNow)));
    }

    [HttpPost("refresh")]
    public async Task<ActionResult<AuthResponseDto>> Refresh(RefreshTokenDto dto)
    {
        var token = await _keycloak.RefreshAsync(dto.RefreshToken);
        if (token is null)
            return Unauthorized(new { message = "Refresh token invalide ou expiré" });

        var claims = KeycloakService.DecodePayload(token.AccessToken);
        return Ok(new AuthResponseDto(
            token.AccessToken,
            token.RefreshToken,
            new UserDto(claims.Id, claims.FirstName, claims.LastName, claims.Email, claims.Role, true, DateTime.UtcNow)));
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(LogoutDto dto)
    {
        await _keycloak.LogoutAsync(dto.RefreshToken);
        return NoContent();
    }

    private async Task SyncProfileWithUsersApi(Guid id, string firstName, string lastName,
        string email, string role, DateTime createdAt)
    {
        try
        {
            var client  = _http.CreateClient("users-api");
            var payload = new { Id = id, FirstName = firstName, LastName = lastName,
                                Email = email, Role = role, IsActive = true, CreatedAt = createdAt };
            var res = await client.PostAsJsonAsync("/internal/profiles", payload);
            _logger.LogInformation("Sync profil Users.Api → {Status}", res.StatusCode);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Sync profil Users.Api indisponible pour user {Id} — inscription maintenue", id);
        }
    }
}
