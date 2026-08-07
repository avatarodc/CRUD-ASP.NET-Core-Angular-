namespace GestionProduits.Dwh.Api.Models;

public class ProduitParJour
{
    public int Id { get; set; }
    public DateOnly DateCreation { get; set; }
    public int NbProduits { get; set; }
    public decimal PrixMoyen { get; set; }
    public decimal PrixMin { get; set; }
    public decimal PrixMax { get; set; }
    public decimal QuantiteMoyenne { get; set; }
}
