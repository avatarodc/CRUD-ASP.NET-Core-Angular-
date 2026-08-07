using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestionProduits.Produits.Api.Migrations;

[Microsoft.EntityFrameworkCore.Infrastructure.DbContext(typeof(Data.ProduitsDbContext))]
[Migration("20260807000002_AddImageUrl")]
public partial class AddImageUrl : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
            ALTER TABLE produits ADD COLUMN IF NOT EXISTS ""ImageUrl"" text;
        ");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
            ALTER TABLE produits DROP COLUMN IF EXISTS ""ImageUrl"";
        ");
    }
}
