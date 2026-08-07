using AutoMapper;
using GestionProduits.Api.Models.DTOs;
using GestionProduits.Api.Models.Entities;
using GestionProduits.Api.Repositories.Interfaces;
using GestionProduits.Api.Services.Interfaces;

namespace GestionProduits.Api.Services.Implementations;

public class ProduitService : IProduitService
{
    private readonly IProduitRepository _repository;
    private readonly IMapper            _mapper;
    private readonly ILogger<ProduitService> _logger;
    private readonly ICacheService      _cache;

    // Préfixe commun à toutes les clés Redis liées aux produits
    private const string CachePrefix  = "produits";
    private const string CacheKeyAll  = $"{CachePrefix}:all";

    private static string CacheKeyById(int id) => $"{CachePrefix}:{id}";

    public ProduitService(
        IProduitRepository repository,
        IMapper mapper,
        ILogger<ProduitService> logger,
        ICacheService cache)
    {
        _repository = repository;
        _mapper     = mapper;
        _logger     = logger;
        _cache      = cache;
    }

    // Pattern Cache-Aside (lecture) :
    //   1. Chercher dans Redis  →  si trouvé : retourner (CACHE HIT)
    //   2. Si absent (CACHE MISS) : interroger PostgreSQL
    //   3. Stocker le résultat dans Redis pour les prochaines requêtes
    //   4. Retourner le résultat
    public async Task<IEnumerable<ProduitDto>> GetAllAsync()
    {
        var cached = await _cache.GetAsync<IEnumerable<ProduitDto>>(CacheKeyAll);
        if (cached is not null)
        {
            _logger.LogInformation("GetAll - CACHE HIT");
            return cached;
        }

        _logger.LogInformation("GetAll - CACHE MISS → requête PostgreSQL");
        var produits = await _repository.GetAllAsync();
        var dtos     = _mapper.Map<IEnumerable<ProduitDto>>(produits);

        await _cache.SetAsync(CacheKeyAll, dtos, TimeSpan.FromMinutes(5));
        return dtos;
    }

    public async Task<ProduitDto?> GetByIdAsync(int id)
    {
        var key    = CacheKeyById(id);
        var cached = await _cache.GetAsync<ProduitDto>(key);
        if (cached is not null)
        {
            _logger.LogInformation("GetById({Id}) - CACHE HIT", id);
            return cached;
        }

        _logger.LogInformation("GetById({Id}) - CACHE MISS → requête PostgreSQL", id);
        var produit = await _repository.GetByIdAsync(id);
        if (produit is null) return null;

        var dto = _mapper.Map<ProduitDto>(produit);
        await _cache.SetAsync(key, dto, TimeSpan.FromMinutes(10));
        return dto;
    }

    // Pattern Cache-Aside (écriture) :
    //   → modifier la DB d'abord, puis invalider le cache
    //   Le cache sera rechargé automatiquement à la prochaine lecture
    public async Task<ProduitDto> CreateAsync(CreateProduitDto dto)
    {
        var produit = _mapper.Map<Produit>(dto);
        produit.CreatedAt = DateTime.UtcNow;
        produit.UpdatedAt = DateTime.UtcNow;

        var created = await _repository.CreateAsync(produit);
        _logger.LogInformation("Produit créé, id={Id} — invalidation cache", created.Id);

        // La liste complète est désormais obsolète → invalider
        await _cache.RemoveAsync(CacheKeyAll);

        return _mapper.Map<ProduitDto>(created);
    }

    public async Task<ProduitDto?> UpdateAsync(int id, UpdateProduitDto dto)
    {
        var produit = _mapper.Map<Produit>(dto);
        var updated = await _repository.UpdateAsync(id, produit);

        if (updated is null)
        {
            _logger.LogWarning("Produit id={Id} non trouvé pour la mise à jour", id);
            return null;
        }

        _logger.LogInformation("Produit mis à jour, id={Id} — invalidation cache", id);

        // Invalider la clé individuelle ET la liste complète
        await Task.WhenAll(
            _cache.RemoveAsync(CacheKeyById(id)),
            _cache.RemoveAsync(CacheKeyAll)
        );

        return _mapper.Map<ProduitDto>(updated);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var deleted = await _repository.DeleteAsync(id);
        if (!deleted)
        {
            _logger.LogWarning("Produit id={Id} non trouvé pour la suppression", id);
            return false;
        }

        _logger.LogInformation("Produit supprimé, id={Id} — invalidation cache", id);

        await Task.WhenAll(
            _cache.RemoveAsync(CacheKeyById(id)),
            _cache.RemoveAsync(CacheKeyAll)
        );

        return true;
    }
}
