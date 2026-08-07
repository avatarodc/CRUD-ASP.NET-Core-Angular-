using GestionProduits.Dwh.Api.Data;
using GestionProduits.Dwh.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionProduits.Dwh.Api.Controllers;

[ApiController]
[Route("api/dwh")]
public class DwhController : ControllerBase
{
    private readonly DwhDbContext _db;
    private readonly RefreshService _refresh;

    public DwhController(DwhDbContext db, RefreshService refresh)
    {
        _db = db;
        _refresh = refresh;
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(CancellationToken ct)
    {
        await _refresh.RefreshAsync(ct);
        return Ok(new { message = "DWH rafraîchi avec succès", at = DateTime.UtcNow });
    }

    [HttpGet("stock")]
    public async Task<IActionResult> GetStock(CancellationToken ct)
    {
        var snapshot = await _db.SnapshotStock
            .OrderByDescending(s => s.SnapshotAt)
            .FirstOrDefaultAsync(ct);

        return snapshot is null
            ? NotFound(new { message = "Aucun snapshot disponible. Déclenchez un refresh." })
            : Ok(snapshot);
    }

    [HttpGet("produits-par-jour")]
    public async Task<IActionResult> GetProduitsParJour(CancellationToken ct)
    {
        var data = await _db.ProduitsParJour
            .OrderBy(p => p.DateCreation)
            .ToListAsync(ct);

        return Ok(data);
    }

    [HttpGet("utilisateurs")]
    public async Task<IActionResult> GetUtilisateurs(CancellationToken ct)
    {
        var stats = await _db.UtilisateursStats
            .OrderByDescending(s => s.SnapshotAt)
            .FirstOrDefaultAsync(ct);

        return stats is null
            ? NotFound(new { message = "Aucun snapshot disponible. Déclenchez un refresh." })
            : Ok(stats);
    }

    [HttpGet("top-valeur")]
    public async Task<IActionResult> GetTopValeur(CancellationToken ct)
    {
        var top = await _db.TopValeurStock
            .OrderBy(t => t.Rang)
            .ToListAsync(ct);

        return Ok(top);
    }
}
