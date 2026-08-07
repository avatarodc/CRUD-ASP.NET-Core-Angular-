namespace GestionProduits.Dwh.Api.Models;

public class SnapshotStock
{
    public int Id { get; set; }
    public DateTime SnapshotAt { get; set; }
    public int NbProduits { get; set; }
    public decimal ValeurTotale { get; set; }
    public int QuantiteTotale { get; set; }
    public int ProduitsRupture { get; set; }
    public int ProduitsFaibleStock { get; set; }
    public int NbAvecImage { get; set; }
    public decimal PrixMoyen { get; set; }
}
