using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Spre.Persistence.Migrations;

/// <summary>Adds protocol markers and serialized WebAuthn options for password + Windows Hello login.</summary>
public partial class AddWindowsHelloLogin : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "WebAuthn",
            table: "LoginChallenges",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "WebAuthnOptionsJson",
            table: "LoginChallenges",
            type: "TEXT",
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "WebAuthn", table: "LoginChallenges");
        migrationBuilder.DropColumn(name: "WebAuthnOptionsJson", table: "LoginChallenges");
    }
}
