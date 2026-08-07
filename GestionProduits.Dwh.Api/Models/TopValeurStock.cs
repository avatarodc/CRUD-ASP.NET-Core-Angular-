namespace GestionProduits.Dwh.Api.Models;

public class TopValeurStock
{
    public int Id { get; set; }
    public int Rang { get; set; }
    public int ProduitId { get; set; }
    public string Nom { get; set; } = string.Empty;
    public decimal Prix { get; set; }
    public int Quantite { get; set; }
    public decimal Valeur { get; set; }
    public DateTime SnapshotAt { get; set; }
}
