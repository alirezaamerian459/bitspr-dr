using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Spre.Persistence.Migrations;

/// <summary>Persists only the non-secret account bindings and one-time copy authorizations.</summary>
[Migration("20261206120000_AddScmeNativeAuthorization")]
public partial class AddScmeNativeAuthorization : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BitwardenAccountBindings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                MemberId = table.Column<Guid>(type: "TEXT", nullable: false),
                BitwardenUserId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                AccountEmail = table.Column<string>(type: "TEXT", maxLength: 320, nullable: false),
                State = table.Column<int>(type: "INTEGER", nullable: false),
                CreatedAtUnixSeconds = table.Column<long>(type: "INTEGER", nullable: false),
                LastSeenAtUnixSeconds = table.Column<long>(type: "INTEGER", nullable: false),
                ApprovedByMemberId = table.Column<Guid>(type: "TEXT", nullable: true),
                ApprovedAtUnixSeconds = table.Column<long>(type: "INTEGER", nullable: true),
                RevokedAtUnixSeconds = table.Column<long>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BitwardenAccountBindings", x => x.Id);
                table.ForeignKey(
                    name: "FK_BitwardenAccountBindings_Members_OrganizationId_MemberId",
                    columns: x => new { x.OrganizationId, x.MemberId },
                    principalTable: "Members",
                    principalColumns: new[] { "OrganizationId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "NativeTransferAuthorizations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                TransferId = table.Column<Guid>(type: "TEXT", nullable: false),
                CredentialId = table.Column<Guid>(type: "TEXT", nullable: false),
                SourceMemberId = table.Column<Guid>(type: "TEXT", nullable: false),
                DestinationMemberId = table.Column<Guid>(type: "TEXT", nullable: false),
                SourceBitwardenUserId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                DestinationBitwardenUserId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                SourceCipherId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                ProviderCredentialId = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                RelyingPartyId = table.Column<string>(type: "TEXT", maxLength: 253, nullable: false),
                DestinationOrganizationId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                DestinationCollectionIdsJson = table.Column<string>(type: "TEXT", maxLength: 8192, nullable: false),
                DestinationCipherId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                CopyOutcome = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                TokenHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                State = table.Column<int>(type: "INTEGER", nullable: false),
                IssuedAtUnixSeconds = table.Column<long>(type: "INTEGER", nullable: false),
                ExpiresAtUnixSeconds = table.Column<long>(type: "INTEGER", nullable: false),
                ConsumedAtUnixSeconds = table.Column<long>(type: "INTEGER", nullable: true),
                CompletedAtUnixSeconds = table.Column<long>(type: "INTEGER", nullable: true),
                LastErrorCode = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NativeTransferAuthorizations", x => x.Id);
                table.ForeignKey(
                    name: "FK_NativeTransferAuthorizations_CredentialTransfers_TransferId",
                    column: x => x.TransferId,
                    principalTable: "CredentialTransfers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_NativeTransferAuthorizations_Credentials_OrganizationId_CredentialId",
                    columns: x => new { x.OrganizationId, x.CredentialId },
                    principalTable: "Credentials",
                    principalColumns: new[] { "OrganizationId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_BitwardenAccountBindings_OrganizationId_MemberId",
            table: "BitwardenAccountBindings",
            columns: new[] { "OrganizationId", "MemberId" },
            unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_BitwardenAccountBindings_OrganizationId_BitwardenUserId",
            table: "BitwardenAccountBindings",
            columns: new[] { "OrganizationId", "BitwardenUserId" },
            unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_NativeTransferAuthorizations_TokenHash",
            table: "NativeTransferAuthorizations",
            column: "TokenHash",
            unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_NativeTransferAuthorizations_OrganizationId_CredentialId",
            table: "NativeTransferAuthorizations",
            columns: new[] { "OrganizationId", "CredentialId" });
        migrationBuilder.CreateIndex(
            name: "IX_NativeTransferAuthorizations_TransferId",
            table: "NativeTransferAuthorizations",
            column: "TransferId");
        migrationBuilder.CreateIndex(
            name: "IX_NativeTransferAuthorizations_OrganizationId_TransferId_State",
            table: "NativeTransferAuthorizations",
            columns: new[] { "OrganizationId", "TransferId", "State" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "NativeTransferAuthorizations");
        migrationBuilder.DropTable(name: "BitwardenAccountBindings");
    }
}
