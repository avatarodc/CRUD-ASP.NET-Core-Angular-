using GestionProduits.Users.Api.Data;
using GestionProduits.Users.Api.Models.DTOs;
using GestionProduits.Users.Api.Models.Entities;
using Microsoft.AspNetCore.Mvc;

namespace GestionProduits.Users.Api.Controllers;

[ApiController]
[Route("internal")]
public class InternalController : ControllerBase
{
    private readonly UsersDbContext              _db;
    private readonly ILogger<InternalController> _logger;

    public InternalController(UsersDbContext db, ILogger<InternalController> logger)
    {
        _db     = db;
        _logger = logger;
    }

    [HttpPost("profiles")]
    public async Task<IActionResult> SyncProfile([FromBody] ProfileSyncDto dto)
    {
        // Appelé par Auth.Api lors d'un register Keycloak (ADR-0001 / ADR-0003)
        var existing = await _db.Users.FindAsync(dto.Id);
        if (existing is not null)
        {
            _logger.LogInformation("Profil déjà présent dans public.users pour user {Id}", dto.Id);
            return Ok();
        }

        _db.Users.Add(new User
        {
            Id           = dto.Id,
            FirstName    = dto.FirstName,
            LastName     = dto.LastName,
            Email        = dto.Email,
            PasswordHash = "keycloak-managed",
            Role         = dto.Role,
            IsActive     = dto.IsActive,
            CreatedAt    = dto.CreatedAt
        });

        await _db.SaveChangesAsync();
        _logger.LogInformation("Profil créé dans public.users pour user {Id}", dto.Id);
        return Ok();
    }
}
