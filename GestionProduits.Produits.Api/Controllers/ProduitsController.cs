using GestionProduits.Produits.Api.Models.DTOs;
using GestionProduits.Produits.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionProduits.Produits.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class ProduitsController : ControllerBase
{
    private readonly IProduitService _service;
    private readonly IImageService _imageService;
    private readonly ILogger<ProduitsController> _logger;

    public ProduitsController(IProduitService service, IImageService imageService, ILogger<ProduitsController> logger)
    {
        _service      = service;
        _imageService = imageService;
        _logger       = logger;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<ProduitDto>>> GetProduits()
        => Ok(await _service.GetAllAsync());

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProduitDto>> GetProduit(int id)
    {
        var produit = await _service.GetByIdAsync(id);
        return produit is null ? NotFound(new { message = $"Produit {id} non trouvé" }) : Ok(produit);
    }

    [HttpPost]
    public async Task<ActionResult<ProduitDto>> CreateProduit(CreateProduitDto dto)
    {
        var produit = await _service.CreateAsync(dto);
        return CreatedAtAction(nameof(GetProduit), new { id = produit.Id }, produit);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ProduitDto>> UpdateProduit(int id, UpdateProduitDto dto)
    {
        var produit = await _service.UpdateAsync(id, dto);
        return produit is null ? NotFound(new { message = $"Produit {id} non trouvé" }) : Ok(produit);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteProduit(int id)
    {
        var deleted = await _service.DeleteAsync(id);
        return deleted ? NoContent() : NotFound(new { message = $"Produit {id} non trouvé" });
    }

    [HttpPost("{id:int}/image")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UploadImage(int id, IFormFile file)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { message = "Fichier image requis" });

        var allowed = new[] { "image/jpeg", "image/png", "image/gif", "image/webp" };
        if (!allowed.Contains(file.ContentType.ToLowerInvariant()))
            return BadRequest(new { message = "Type non supporté. Formats acceptés : jpeg, png, gif, webp" });

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        ms.Position = 0;

        var key = await _imageService.UploadProductImageAsync(id, ms, file.FileName, file.ContentType);
        if (key is null)
            return NotFound(new { message = $"Produit {id} non trouvé" });

        _logger.LogInformation("Image uploadée pour produit {Id}: {Key}", id, key);
        return Ok(new { objectKey = key, message = "Image uploadée avec succès" });
    }

    [HttpGet("{id:int}/image")]
    public async Task<IActionResult> DownloadImage(int id)
    {
        var result = await _imageService.DownloadProductImageAsync(id);
        if (result is null)
            return NotFound(new { message = $"Aucune image pour le produit {id}" });

        return File(result.Value.Data, result.Value.ContentType, result.Value.FileName);
    }
}
