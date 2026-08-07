namespace GestionProduits.Dwh.Api.Models;

public class UtilisateursStats
{
    public int Id { get; set; }
    public DateTime SnapshotAt { get; set; }
    public int NbTotal { get; set; }
    public int NbActifs { get; set; }
    public int NbAdmins { get; set; }
    public int Inscrits7Jours { get; set; }
    public int Inscrits30Jours { get; set; }
}
