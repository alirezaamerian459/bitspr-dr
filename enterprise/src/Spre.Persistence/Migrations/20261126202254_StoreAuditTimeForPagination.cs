using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Spre.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StoreAuditTimeForPagination : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Convert legacy ISO timestamps before SQLite rebuilds the column with INTEGER affinity.
            migrationBuilder.Sql("UPDATE Audit SET OccurredAtUtc = CAST(ROUND((julianday(OccurredAtUtc) - 2440587.5) * 86400000.0) AS INTEGER) WHERE typeof(OccurredAtUtc) = 'text' AND instr(OccurredAtUtc, '-') > 0;");
            migrationBuilder.AlterColumn<long>(
                name: "OccurredAtUtc",
                table: "Audit",
                type: "INTEGER",
                nullable: false,
                oldClrType: typeof(DateTimeOffset),
                oldType: "TEXT");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE Audit SET OccurredAtUtc = strftime('%Y-%m-%d %H:%M:%f+00:00', OccurredAtUtc / 1000.0, 'unixepoch') WHERE typeof(OccurredAtUtc) = 'integer';");
            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "OccurredAtUtc",
                table: "Audit",
                type: "TEXT",
                nullable: false,
                oldClrType: typeof(long),
                oldType: "INTEGER");
        }
    }
}
