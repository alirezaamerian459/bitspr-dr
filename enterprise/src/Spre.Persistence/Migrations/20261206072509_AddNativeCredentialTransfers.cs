using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Spre.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNativeCredentialTransfers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CredentialTransfers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    InitiatedByMemberId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SourceMemberId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DestinationMemberId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    State = table.Column<int>(type: "INTEGER", nullable: false),
                    RequestedCount = table.Column<int>(type: "INTEGER", nullable: false),
                    VerifiedCount = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAtUnixSeconds = table.Column<long>(type: "INTEGER", nullable: false),
                    CompletedAtUnixSeconds = table.Column<long>(type: "INTEGER", nullable: true),
                    LastErrorCode = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CredentialTransfers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CredentialTransfers_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExternalVaultCopyBindings",
                columns: table => new
                {
                    OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CredentialId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MemberId = table.Column<Guid>(type: "TEXT", nullable: false),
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
                    table.PrimaryKey("PK_ExternalVaultCopyBindings", x => new { x.OrganizationId, x.CredentialId, x.MemberId });
                    table.ForeignKey(
                        name: "FK_ExternalVaultCopyBindings_Credentials_OrganizationId_CredentialId",
                        columns: x => new { x.OrganizationId, x.CredentialId },
                        principalTable: "Credentials",
                        principalColumns: new[] { "OrganizationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExternalVaultCopyBindings_Members_OrganizationId_MemberId",
                        columns: x => new { x.OrganizationId, x.MemberId },
                        principalTable: "Members",
                        principalColumns: new[] { "OrganizationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CredentialTransferItems",
                columns: table => new
                {
                    TransferId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CredentialId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DestinationMemberId = table.Column<Guid>(type: "TEXT", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    State = table.Column<int>(type: "INTEGER", nullable: false),
                    VerifiedAtUnixSeconds = table.Column<long>(type: "INTEGER", nullable: true),
                    LastErrorCode = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CredentialTransferItems", x => new { x.TransferId, x.CredentialId, x.DestinationMemberId });
                    table.ForeignKey(
                        name: "FK_CredentialTransferItems_CredentialTransfers_TransferId",
                        column: x => x.TransferId,
                        principalTable: "CredentialTransfers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CredentialTransferItems_Credentials_OrganizationId_CredentialId",
                        columns: x => new { x.OrganizationId, x.CredentialId },
                        principalTable: "Credentials",
                        principalColumns: new[] { "OrganizationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CredentialTransferItems_Members_OrganizationId_DestinationMemberId",
                        columns: x => new { x.OrganizationId, x.DestinationMemberId },
                        principalTable: "Members",
                        principalColumns: new[] { "OrganizationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CredentialTransferItems_OrganizationId_CredentialId_DestinationMemberId_State",
                table: "CredentialTransferItems",
                columns: new[] { "OrganizationId", "CredentialId", "DestinationMemberId", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_CredentialTransferItems_OrganizationId_DestinationMemberId",
                table: "CredentialTransferItems",
                columns: new[] { "OrganizationId", "DestinationMemberId" });

            migrationBuilder.CreateIndex(
                name: "IX_CredentialTransfers_OrganizationId_State_CreatedAtUnixSeconds",
                table: "CredentialTransfers",
                columns: new[] { "OrganizationId", "State", "CreatedAtUnixSeconds" });

            migrationBuilder.CreateIndex(
                name: "IX_ExternalVaultCopyBindings_OrganizationId_MemberId_State",
                table: "ExternalVaultCopyBindings",
                columns: new[] { "OrganizationId", "MemberId", "State" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CredentialTransferItems");

            migrationBuilder.DropTable(
                name: "ExternalVaultCopyBindings");

            migrationBuilder.DropTable(
                name: "CredentialTransfers");
        }
    }
}
