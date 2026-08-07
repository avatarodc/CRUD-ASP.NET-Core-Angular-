using GestionProduits.Dwh.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace GestionProduits.Dwh.Api.Services;

public class RefreshService
{
    private readonly DwhDbContext _db;
    private readonly ILogger<RefreshService> _logger;

    public RefreshService(DwhDbContext db, ILogger<RefreshService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task RefreshAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("DWH refresh démarré à {Time}", DateTime.UtcNow);
        var sw = System.Diagnostics.Stopwatch.StartNew();

        using var tx = await _db.Database.BeginTransactionAsync(ct);
        try
        {
            await RefreshSnapshotStockAsync(ct);
            await RefreshProduitsParJourAsync(ct);
            await RefreshUtilisateursStatsAsync(ct);
            await RefreshTopValeurStockAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }

        sw.Stop();
        _logger.LogInformation("DWH refresh terminé en {Ms} ms", sw.ElapsedMilliseconds);
    }

    private async Task RefreshSnapshotStockAsync(CancellationToken ct)
    {
        await _db.Database.ExecuteSqlRawAsync(
            @"DELETE FROM dwh.snapshot_stock;", ct);

        await _db.Database.ExecuteSqlRawAsync(@"
            INSERT INTO dwh.snapshot_stock
                (""SnapshotAt"", ""NbProduits"", ""ValeurTotale"", ""QuantiteTotale"",
                 ""ProduitsRupture"", ""ProduitsFaibleStock"", ""NbAvecImage"", ""PrixMoyen"")
            SELECT
                now() AT TIME ZONE 'UTC',
                COUNT(*),
                COALESCE(SUM(""Prix"" * ""Quantite""), 0),
                COALESCE(SUM(""Quantite""), 0),
                COUNT(*) FILTER (WHERE ""Quantite"" = 0),
                COUNT(*) FILTER (WHERE ""Quantite"" BETWEEN 1 AND 4),
                COUNT(*) FILTER (WHERE ""ImageUrl"" IS NOT NULL),
                COALESCE(AVG(""Prix""), 0)
            FROM public.produits;", ct);
    }

    private async Task RefreshProduitsParJourAsync(CancellationToken ct)
    {
        await _db.Database.ExecuteSqlRawAsync(
            @"DELETE FROM dwh.produits_par_jour;", ct);

        await _db.Database.ExecuteSqlRawAsync(@"
            INSERT INTO dwh.produits_par_jour
                (""DateCreation"", ""NbProduits"", ""PrixMoyen"", ""PrixMin"", ""PrixMax"", ""QuantiteMoyenne"")
            SELECT
                DATE(""CreatedAt""),
                COUNT(*),
                COALESCE(AVG(""Prix""), 0),
                COALESCE(MIN(""Prix""), 0),
                COALESCE(MAX(""Prix""), 0),
                COALESCE(AVG(""Quantite""), 0)
            FROM public.produits
            GROUP BY DATE(""CreatedAt"")
            ORDER BY DATE(""CreatedAt"");", ct);
    }

    private async Task RefreshUtilisateursStatsAsync(CancellationToken ct)
    {
        await _db.Database.ExecuteSqlRawAsync(
            @"DELETE FROM dwh.utilisateurs_stats;", ct);

        await _db.Database.ExecuteSqlRawAsync(@"
            INSERT INTO dwh.utilisateurs_stats
                (""SnapshotAt"", ""NbTotal"", ""NbActifs"", ""NbAdmins"",
                 ""Inscrits7Jours"", ""Inscrits30Jours"")
            SELECT
                now() AT TIME ZONE 'UTC',
                COUNT(*),
                COUNT(*) FILTER (WHERE ""IsActive"" = true),
                COUNT(*) FILTER (WHERE ""Role"" = 'Admin'),
                COUNT(*) FILTER (WHERE ""CreatedAt"" >= now() - INTERVAL '7 days'),
                COUNT(*) FILTER (WHERE ""CreatedAt"" >= now() - INTERVAL '30 days')
            FROM public.users;", ct);
    }

    private async Task RefreshTopValeurStockAsync(CancellationToken ct)
    {
        await _db.Database.ExecuteSqlRawAsync(
            @"DELETE FROM dwh.top_valeur_stock;", ct);

        await _db.Database.ExecuteSqlRawAsync(@"
            INSERT INTO dwh.top_valeur_stock
                (""Rang"", ""ProduitId"", ""Nom"", ""Prix"", ""Quantite"", ""Valeur"", ""SnapshotAt"")
            SELECT
                ROW_NUMBER() OVER (ORDER BY (""Prix"" * ""Quantite"") DESC),
                ""Id"",
                ""Nom"",
                ""Prix"",
                ""Quantite"",
                (""Prix"" * ""Quantite""),
                now() AT TIME ZONE 'UTC'
            FROM public.produits
            ORDER BY (""Prix"" * ""Quantite"") DESC
            LIMIT 10;", ct);
    }
}
