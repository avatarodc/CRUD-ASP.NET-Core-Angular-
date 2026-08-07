using GestionProduits.Produits.Api.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace GestionProduits.Produits.Api.Data;

public class ProduitsDbContext : DbContext
{
    public ProduitsDbContext(DbContextOptions<ProduitsDbContext> options) : base(options) { }

    public DbSet<Produit> Produits { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Produit>(entity =>
        {
            entity.ToTable("produits");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Nom).HasMaxLength(100).IsRequired();
            entity.Property(p => p.Description).HasColumnType("text");
            entity.Property(p => p.Prix).HasColumnType("numeric(10,2)");
        });
    }
}
