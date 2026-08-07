using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestionProduits.Dwh.Api.Migrations;

[Microsoft.EntityFrameworkCore.Infrastructure.DbContext(typeof(Data.DwhDbContext))]
[Migration("20260807000003_CreateDwhSchema")]
public partial class CreateDwhSchema : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
            CREATE SCHEMA IF NOT EXISTS dwh;

            CREATE TABLE IF NOT EXISTS dwh.snapshot_stock (
                ""Id""                  SERIAL PRIMARY KEY,
                ""SnapshotAt""          TIMESTAMPTZ NOT NULL DEFAULT (now() AT TIME ZONE 'UTC'),
                ""NbProduits""          INT NOT NULL DEFAULT 0,
                ""ValeurTotale""        NUMERIC(18,2) NOT NULL DEFAULT 0,
                ""QuantiteTotale""      INT NOT NULL DEFAULT 0,
                ""ProduitsRupture""     INT NOT NULL DEFAULT 0,
                ""ProduitsFaibleStock"" INT NOT NULL DEFAULT 0,
                ""NbAvecImage""         INT NOT NULL DEFAULT 0,
                ""PrixMoyen""           NUMERIC(18,2) NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS dwh.produits_par_jour (
                ""Id""              SERIAL PRIMARY KEY,
                ""DateCreation""    DATE NOT NULL,
                ""NbProduits""      INT NOT NULL DEFAULT 0,
                ""PrixMoyen""       NUMERIC(18,2) NOT NULL DEFAULT 0,
                ""PrixMin""         NUMERIC(18,2) NOT NULL DEFAULT 0,
                ""PrixMax""         NUMERIC(18,2) NOT NULL DEFAULT 0,
                ""QuantiteMoyenne"" NUMERIC(18,2) NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS dwh.utilisateurs_stats (
                ""Id""              SERIAL PRIMARY KEY,
                ""SnapshotAt""      TIMESTAMPTZ NOT NULL DEFAULT (now() AT TIME ZONE 'UTC'),
                ""NbTotal""         INT NOT NULL DEFAULT 0,
                ""NbActifs""        INT NOT NULL DEFAULT 0,
                ""NbAdmins""        INT NOT NULL DEFAULT 0,
                ""Inscrits7Jours""  INT NOT NULL DEFAULT 0,
                ""Inscrits30Jours"" INT NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS dwh.top_valeur_stock (
                ""Id""          SERIAL PRIMARY KEY,
                ""Rang""        INT NOT NULL,
                ""ProduitId""   INT NOT NULL,
                ""Nom""         TEXT NOT NULL,
                ""Prix""        NUMERIC(18,2) NOT NULL DEFAULT 0,
                ""Quantite""    INT NOT NULL DEFAULT 0,
                ""Valeur""      NUMERIC(18,2) NOT NULL DEFAULT 0,
                ""SnapshotAt""  TIMESTAMPTZ NOT NULL DEFAULT (now() AT TIME ZONE 'UTC')
            );
        ");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP SCHEMA IF EXISTS dwh CASCADE;");
    }
}
