using GestionProduits.Produits.Api.Data;
using GestionProduits.Produits.Api.Models.Entities;
using GestionProduits.Produits.Api.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GestionProduits.Produits.Api.Repositories.Implementations;

public class ProduitRepository : IProduitRepository
{
    private readonly ProduitsDbContext _context;

    public ProduitRepository(ProduitsDbContext context) => _context = context;

    public async Task<IEnumerable<Produit>> GetAllAsync()
        => await _context.Produits.ToListAsync();

    public async Task<Produit?> GetByIdAsync(int id)
        => await _context.Produits.FindAsync(id);

    public async Task<Produit> CreateAsync(Produit produit)
    {
        _context.Produits.Add(produit);
        await _context.SaveChangesAsync();
        return produit;
    }

    public async Task<Produit?> UpdateAsync(int id, Produit produit)
    {
        var existing = await _context.Produits.FindAsync(id);
        if (existing is null) return null;

        existing.Nom         = produit.Nom;
        existing.Description = produit.Description;
        existing.Prix        = produit.Prix;
        existing.Quantite    = produit.Quantite;
        existing.UpdatedAt   = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return existing;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var produit = await _context.Produits.FindAsync(id);
        if (produit is null) return false;

        _context.Produits.Remove(produit);
        await _context.SaveChangesAsync();
        return true;
    }
}
