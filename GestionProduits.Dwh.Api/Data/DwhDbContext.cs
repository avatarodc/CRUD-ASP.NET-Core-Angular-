using GestionProduits.Dwh.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace GestionProduits.Dwh.Api.Data;

public class DwhDbContext : DbContext
{
    public DbSet<SnapshotStock> SnapshotStock => Set<SnapshotStock>();
    public DbSet<ProduitParJour> ProduitsParJour => Set<ProduitParJour>();
    public DbSet<UtilisateursStats> UtilisateursStats => Set<UtilisateursStats>();
    public DbSet<TopValeurStock> TopValeurStock => Set<TopValeurStock>();

    public DwhDbContext(DbContextOptions<DwhDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.HasDefaultSchema("dwh");

        mb.Entity<SnapshotStock>().ToTable("snapshot_stock");
        mb.Entity<ProduitParJour>().ToTable("produits_par_jour");
        mb.Entity<UtilisateursStats>().ToTable("utilisateurs_stats");
        mb.Entity<TopValeurStock>().ToTable("top_valeur_stock");
    }
}
