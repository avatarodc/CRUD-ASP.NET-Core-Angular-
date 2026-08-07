using System.Net.Http.Json;
using GestionProduits.Auth.Api.Data;
using GestionProduits.Auth.Api.Models.DTOs;
using GestionProduits.Auth.Api.Models.Entities;
using GestionProduits.Auth.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionProduits.Auth.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AuthDbContext      _db;
    private readonly ITokenService      _tokens;
    private readonly IHttpClientFactory _http;
    private readonly ILogger<AuthController> _logger;

    public AuthController(AuthDbContext db, ITokenService tokens, IHttpClientFactory http, ILogger<AuthController> logger)
    {
        _db     = db;
        _tokens = tokens;
        _http   = http;
        _logger = logger;
    }

    [HttpPost("register")]
    public async Task<ActionResult<AuthResponseDto>> Register(RegisterDto dto)
    {
        if (await _db.Users.AnyAsync(u => u.Email == dto.Email.ToLower()))
            return Conflict(new { message = "Email déjà utilisé" });

        var user = new User
        {
            FirstName          = dto.FirstName.Trim(),
            LastName           = dto.LastName.Trim(),
            Email              = dto.Email.ToLower().Trim(),
            PasswordHash       = BCrypt.Net.BCrypt.HashPassword(dto.Password),
            RefreshToken       = _tokens.GenerateRefreshToken(),
            RefreshTokenExpiry = DateTime.UtcNow.AddDays(7)
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        // Appel inter-services (exception documentée ADR-0001)
        await SyncProfileWithUsersApi(user);

        return Ok(BuildResponse(user));
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponseDto>> Login(LoginDto dto)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == dto.Email.ToLower());

        if (user is null || !BCrypt.Net.BCrypt.Verify(dto.Password, user.PasswordHash))
            return Unauthorized(new { message = "Email ou mot de passe incorrect" });

        if (!user.IsActive)
            return Forbid();

        user.RefreshToken       = _tokens.GenerateRefreshToken();
        user.RefreshTokenExpiry = DateTime.UtcNow.AddDays(7);
        await _db.SaveChangesAsync();

        return Ok(BuildResponse(user));
    }

    [HttpPost("refresh")]
    public async Task<ActionResult<AuthResponseDto>> Refresh(RefreshTokenDto dto)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u =>
            u.RefreshToken == dto.RefreshToken &&
            u.RefreshTokenExpiry > DateTime.UtcNow);

        if (user is null)
            return Unauthorized(new { message = "Refresh token invalide ou expiré" });

        user.RefreshToken       = _tokens.GenerateRefreshToken();
        user.RefreshTokenExpiry = DateTime.UtcNow.AddDays(7);
        await _db.SaveChangesAsync();

        return Ok(BuildResponse(user));
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(LogoutDto dto)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.RefreshToken == dto.RefreshToken);
        if (user is not null)
        {
            user.RefreshToken       = null;
            user.RefreshTokenExpiry = null;
            await _db.SaveChangesAsync();
        }
        return NoContent();
    }

    private async Task SyncProfileWithUsersApi(User user)
    {
        try
        {
            var client = _http.CreateClient("users-api");
            var payload = new
            {
                user.Id, user.FirstName, user.LastName,
                user.Email, user.Role, user.IsActive, user.CreatedAt
            };
            var response = await client.PostAsJsonAsync("/internal/profiles", payload);
            _logger.LogInformation("Sync profil Users.Api → {Status}", response.StatusCode);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Sync profil Users.Api indisponible pour user {Id} — inscription maintenue", user.Id);
        }
    }

    private AuthResponseDto BuildResponse(User user) => new(
        AccessToken:  _tokens.GenerateAccessToken(user),
        RefreshToken: user.RefreshToken!,
        User: new UserDto(user.Id, user.FirstName, user.LastName, user.Email, user.Role, user.IsActive, user.CreatedAt));
}
