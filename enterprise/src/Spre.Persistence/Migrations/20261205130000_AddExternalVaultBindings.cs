using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Spre.Persistence.Migrations;

public partial class AddExternalVaultBindings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "WebAuthnCredentialId",
            table: "Credentials",
            type: "TEXT",
            maxLength: 512,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "ExternalVaultBindings",
            columns: table => new
            {
                CredentialId = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                ProviderOrigin = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                BitwardenOrganizationId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                BitwardenCollectionId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                BitwardenCipherId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                State = table.Column<int>(type: "INTEGER", nullable: false),
                LastObservedAtUnixSeconds = table.Column<long>(type: "INTEGER", nullable: false),
                LastErrorCode = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExternalVaultBindings", x => x.CredentialId);
                table.ForeignKey(
                    name: "FK_ExternalVaultBindings_Credentials_OrganizationId_CredentialId",
                    columns: x => new { x.OrganizationId, x.CredentialId },
                    principalTable: "Credentials",
                    principalColumns: new[] { "OrganizationId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Credentials_OrganizationId_WebAuthnCredentialId",
            table: "Credentials",
            columns: new[] { "OrganizationId", "WebAuthnCredentialId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ExternalVaultBindings_OrganizationId_BitwardenOrganizationId_BitwardenCipherId",
            table: "ExternalVaultBindings",
            columns: new[] { "OrganizationId", "BitwardenOrganizationId", "BitwardenCipherId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ExternalVaultBindings_OrganizationId_CredentialId",
            table: "ExternalVaultBindings",
            columns: new[] { "OrganizationId", "CredentialId" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "ExternalVaultBindings");
        migrationBuilder.DropIndex(name: "IX_Credentials_OrganizationId_WebAuthnCredentialId", table: "Credentials");
        migrationBuilder.DropColumn(name: "WebAuthnCredentialId", table: "Credentials");
    }
}
