using System.Text.Json;
using GestionProduits.Api.Services.Interfaces;
using Microsoft.Extensions.Caching.Distributed;

namespace GestionProduits.Api.Services.Implementations;

// Redis est accessible via IDistributedCache : .NET fournit cette abstraction,
// StackExchangeRedis en est l'implémentation concrète.
public class CacheService : ICacheService
{
    private readonly IDistributedCache _cache;
    private readonly ILogger<CacheService> _logger;

    private static readonly TimeSpan DefaultExpiry = TimeSpan.FromMinutes(5);

    public CacheService(IDistributedCache cache, ILogger<CacheService> logger)
    {
        _cache  = cache;
        _logger = logger;
    }

    // Lire depuis Redis : désérialise le JSON stocké en objet typé
    public async Task<T?> GetAsync<T>(string key)
    {
        try
        {
            var json = await _cache.GetStringAsync(key);
            if (json is null) return default;

            _logger.LogDebug("Cache HIT pour la clé {Key}", key);
            return JsonSerializer.Deserialize<T>(json);
        }
        catch (Exception ex)
        {
            // Redis indisponible → on laisse passer (dégradation gracieuse)
            _logger.LogWarning(ex, "Impossible de lire le cache pour la clé {Key}", key);
            return default;
        }
    }

    // Écrire dans Redis : sérialise l'objet en JSON puis stocke avec TTL
    public async Task SetAsync<T>(string key, T value, TimeSpan? expiry = null)
    {
        try
        {
            var json    = JsonSerializer.Serialize(value);
            var options = new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = expiry ?? DefaultExpiry
            };
            await _cache.SetStringAsync(key, json, options);
            _logger.LogDebug("Cache SET pour la clé {Key} (TTL={Expiry})", key, expiry ?? DefaultExpiry);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Impossible d'écrire dans le cache pour la clé {Key}", key);
        }
    }

    // Supprimer une clé précise (ex: invalidation d'un produit modifié)
    public async Task RemoveAsync(string key)
    {
        try
        {
            await _cache.RemoveAsync(key);
            _logger.LogDebug("Cache REMOVE pour la clé {Key}", key);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Impossible de supprimer la clé {Key} du cache", key);
        }
    }

    // Supprimer toutes les clés qui commencent par un préfixe (ex: "produits:")
    // Utile pour invalider un groupe de clés d'un coup
    public async Task RemoveByPrefixAsync(string prefix)
    {
        // IDistributedCache n'a pas de scan natif ; on supprime les clés connues
        // Pour un vrai scan Redis, utiliser IConnectionMultiplexer directement.
        // Ici on supprime la clé "préfixe:all" qui couvre le cas le plus fréquent.
        await RemoveAsync($"{prefix}:all");
    }
}
