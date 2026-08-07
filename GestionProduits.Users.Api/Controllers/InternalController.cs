using GestionProduits.Users.Api.Models.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace GestionProduits.Users.Api.Controllers;

[ApiController]
[Route("internal")]
public class InternalController : ControllerBase
{
    private readonly ILogger<InternalController> _logger;

    public InternalController(ILogger<InternalController> logger) => _logger = logger;

    [HttpPost("profiles")]
    public IActionResult SyncProfile([FromBody] ProfileSyncDto dto)
    {
        // Appel depuis Auth.Api lors d'un register (ADR-0001)
        // La table users est partagée — l'enregistrement existe déjà.
        // Ce point d'entrée documente le flux inter-services et peut évoluer
        // (envoi d'email, initialisation de préférences, etc.)
        _logger.LogInformation("Profil synchronisé depuis Auth.Api pour user {Id}", dto.Id);
        return Ok();
    }
}
