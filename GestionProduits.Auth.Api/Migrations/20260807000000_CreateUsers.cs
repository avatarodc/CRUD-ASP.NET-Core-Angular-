using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestionProduits.Auth.Api.Migrations;

[Microsoft.EntityFrameworkCore.Infrastructure.DbContext(typeof(Data.AuthDbContext))]
[Migration("20260807000000_CreateUsers")]
public partial class CreateUsers : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // IF NOT EXISTS : idempotent pour les déploiements sur base existante
        migrationBuilder.Sql(@"
            CREATE TABLE IF NOT EXISTS users (
                ""Id""                  uuid NOT NULL,
                ""FirstName""           character varying(100) NOT NULL,
                ""LastName""            character varying(100) NOT NULL,
                ""Email""               character varying(150) NOT NULL,
                ""PasswordHash""        text NOT NULL,
                ""Role""                character varying(20) NOT NULL DEFAULT 'User',
                ""IsActive""            boolean NOT NULL DEFAULT true,
                ""RefreshToken""        text,
                ""RefreshTokenExpiry""  timestamp with time zone,
                ""CreatedAt""           timestamp with time zone NOT NULL DEFAULT now(),
                ""UpdatedAt""           timestamp with time zone,
                CONSTRAINT ""PK_users"" PRIMARY KEY (""Id"")
            );
            CREATE UNIQUE INDEX IF NOT EXISTS ""IX_users_Email"" ON users (""Email"");
        ");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "users");
    }
}
