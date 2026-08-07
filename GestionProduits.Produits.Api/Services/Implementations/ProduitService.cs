using AutoMapper;
using GestionProduits.Produits.Api.Models.DTOs;
using GestionProduits.Produits.Api.Models.Entities;
using GestionProduits.Produits.Api.Repositories.Interfaces;
using GestionProduits.Produits.Api.Services.Interfaces;

namespace GestionProduits.Produits.Api.Services.Implementations;

public class ProduitService : IProduitService
{
    private readonly IProduitRepository     _repository;
    private readonly IMapper                _mapper;
    private readonly ILogger<ProduitService> _logger;
    private readonly ICacheService          _cache;

    private const string CacheKeyAll             = "produits:all";
    private static string CacheKeyById(int id)  => $"produits:{id}";

    public ProduitService(IProduitRepository repository, IMapper mapper, ILogger<ProduitService> logger, ICacheService cache)
    {
        _repository = repository;
        _mapper     = mapper;
        _logger     = logger;
        _cache      = cache;
    }

    public async Task<IEnumerable<ProduitDto>> GetAllAsync()
    {
        var cached = await _cache.GetAsync<IEnumerable<ProduitDto>>(CacheKeyAll);
        if (cached is not null) { _logger.LogInformation("GetAll - CACHE HIT"); return cached; }

        _logger.LogInformation("GetAll - CACHE MISS → PostgreSQL");
        var produits = await _repository.GetAllAsync();
        var dtos     = _mapper.Map<IEnumerable<ProduitDto>>(produits);
        await _cache.SetAsync(CacheKeyAll, dtos, TimeSpan.FromMinutes(5));
        return dtos;
    }

    public async Task<ProduitDto?> GetByIdAsync(int id)
    {
        var key    = CacheKeyById(id);
        var cached = await _cache.GetAsync<ProduitDto>(key);
        if (cached is not null) { _logger.LogInformation("GetById({Id}) - CACHE HIT", id); return cached; }

        _logger.LogInformation("GetById({Id}) - CACHE MISS → PostgreSQL", id);
        var produit = await _repository.GetByIdAsync(id);
        if (produit is null) return null;

        var dto = _mapper.Map<ProduitDto>(produit);
        await _cache.SetAsync(key, dto, TimeSpan.FromMinutes(10));
        return dto;
    }

    public async Task<ProduitDto> CreateAsync(CreateProduitDto dto)
    {
        var produit = _mapper.Map<Produit>(dto);
        produit.CreatedAt = produit.UpdatedAt = DateTime.UtcNow;

        var created = await _repository.CreateAsync(produit);
        _logger.LogInformation("Produit créé id={Id} — invalidation cache", created.Id);
        await _cache.RemoveAsync(CacheKeyAll);
        return _mapper.Map<ProduitDto>(created);
    }

    public async Task<ProduitDto?> UpdateAsync(int id, UpdateProduitDto dto)
    {
        var produit = _mapper.Map<Produit>(dto);
        var updated = await _repository.UpdateAsync(id, produit);
        if (updated is null) { _logger.LogWarning("Produit {Id} non trouvé", id); return null; }

        _logger.LogInformation("Produit mis à jour id={Id} — invalidation cache", id);
        await Task.WhenAll(_cache.RemoveAsync(CacheKeyById(id)), _cache.RemoveAsync(CacheKeyAll));
        return _mapper.Map<ProduitDto>(updated);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var deleted = await _repository.DeleteAsync(id);
        if (!deleted) { _logger.LogWarning("Produit {Id} non trouvé", id); return false; }

        _logger.LogInformation("Produit supprimé id={Id} — invalidation cache", id);
        await Task.WhenAll(_cache.RemoveAsync(CacheKeyById(id)), _cache.RemoveAsync(CacheKeyAll));
        return true;
    }
}
