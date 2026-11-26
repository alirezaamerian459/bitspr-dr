using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Spre.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMfaAccountLockout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FailedAttempts",
                table: "Mfa",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<long>(
                name: "LockedUntilUnixSeconds",
                table: "Mfa",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FailedAttempts",
                table: "Mfa");

            migrationBuilder.DropColumn(
                name: "LockedUntilUnixSeconds",
                table: "Mfa");
        }
    }
}
